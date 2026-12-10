terraform {
  required_version = ">= 1.3"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 5.0"
    }
    archive = {
      source  = "hashicorp/archive"
      version = "~> 2.4"
    }
  }
}

provider "aws" {
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "internal-notes-tool"
    }
  }
}

# ---------------------------------------------------------------- DynamoDB
resource "aws_dynamodb_table" "notes" {
  name         = "notes"
  billing_mode = "PAY_PER_REQUEST"
  hash_key     = "noteId"

  attribute {
    name = "noteId"
    type = "S"
  }

  tags = {
    Name = "notes"
  }
}

# ---------------------------------------------------------------- Lambda
resource "aws_cloudwatch_log_group" "lambda" {
  name              = "/aws/lambda/internal-notes-handler"
  retention_in_days = 7

  tags = {
    Name = "internal-notes-handler-logs"
  }
}

data "archive_file" "handler" {
  type        = "zip"
  source_file = "${path.module}/handler.py"
  output_path = "${path.module}/handler.zip"
}

resource "aws_iam_role" "lambda" {
  name               = "internal-notes-handler-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume.json

  tags = {
    Name = "internal-notes-handler-role"
  }
}

data "aws_iam_policy_document" "lambda_assume" {
  statement {
    effect = "Allow"

    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

data "aws_iam_policy_document" "lambda_notes_table" {
  statement {
    sid    = "NotesTableReadWrite"
    effect = "Allow"

    actions = [
      "dynamodb:GetItem",
      "dynamodb:PutItem",
      "dynamodb:Query",
      "dynamodb:UpdateItem",
    ]

    resources = [aws_dynamodb_table.notes.arn]
  }
}

resource "aws_iam_policy" "lambda_notes_table" {
  name        = "internal-notes-handler-dynamodb"
  description = "Read/write access to the notes table only"
  policy      = data.aws_iam_policy_document.lambda_notes_table.json

  tags = {
    Name = "internal-notes-handler-dynamodb"
  }
}

resource "aws_iam_role_policy_attachment" "lambda_notes_table" {
  role       = aws_iam_role.lambda.name
  policy_arn = aws_iam_policy.lambda_notes_table.arn
}

resource "aws_lambda_function" "notes" {
  function_name    = "internal-notes-handler"
  role             = aws_iam_role.lambda.arn
  runtime          = "python3.12"
  handler          = "handler.handler"
  filename         = data.archive_file.handler.output_path
  source_code_hash = data.archive_file.handler.output_base64sha256
  timeout          = 10

  environment {
    variables = {
      TABLE_NAME = aws_dynamodb_table.notes.name
    }
  }

  tags = {
    Name = "internal-notes-handler"
  }

  depends_on = [aws_cloudwatch_log_group.lambda]
}

# ---------------------------------------------------------------- HTTP API
resource "aws_apigatewayv2_api" "notes" {
  name          = "internal-notes-api"
  protocol_type = "HTTP"

  tags = {
    Name = "internal-notes-api"
  }
}

resource "aws_apigatewayv2_integration" "notes" {
  api_id                 = aws_apigatewayv2_api.notes.id
  integration_type       = "AWS_PROXY"
  integration_uri        = aws_lambda_function.notes.invoke_arn
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "health" {
  api_id    = aws_apigatewayv2_api.notes.id
  route_key = "GET /health"
  target    = "integrations/${aws_apigatewayv2_integration.notes.id}"
}

resource "aws_apigatewayv2_route" "notes" {
  api_id    = aws_apigatewayv2_api.notes.id
  route_key = "POST /notes"
  target    = "integrations/${aws_apigatewayv2_integration.notes.id}"
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.notes.id
  name        = "$default"
  auto_deploy = true

  tags = {
    Name = "internal-notes-api-default-stage"
  }
}

resource "aws_lambda_permission" "apigateway" {
  statement_id  = "AllowHTTPAPIGatewayInvoke"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.notes.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.notes.execution_arn}/*/*"
}
