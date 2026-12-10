data "aws_iam_policy_document" "lambda_assume_role" {
  statement {
    effect  = "Allow"
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["lambda.amazonaws.com"]
    }
  }
}

resource "aws_iam_role" "notes" {
  name               = "notes-lambda-role"
  assume_role_policy = data.aws_iam_policy_document.lambda_assume_role.json

  tags = {
    Name = "notes-lambda-role"
  }
}

data "aws_iam_policy_document" "notes_lambda" {
  statement {
    sid    = "NotesTableReadWrite"
    effect = "Allow"
    actions = [
      "dynamodb:GetItem",
      "dynamodb:PutItem",
    ]
    resources = [aws_dynamodb_table.notes.arn]
  }

  statement {
    sid    = "OwnLogs"
    effect = "Allow"
    actions = [
      "logs:CreateLogStream",
      "logs:PutLogEvents",
    ]
    resources = ["${aws_cloudwatch_log_group.notes.arn}:*"]
  }
}

resource "aws_iam_role_policy" "notes_lambda" {
  name   = "notes-lambda-policy"
  role   = aws_iam_role.notes.id
  policy = data.aws_iam_policy_document.notes_lambda.json
}
