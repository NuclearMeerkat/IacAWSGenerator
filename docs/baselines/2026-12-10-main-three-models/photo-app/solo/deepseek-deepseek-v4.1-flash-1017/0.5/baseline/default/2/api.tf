resource "aws_api_gateway_rest_api" "photos" {
  name        = "${local.project}-api"
  description = "Photo app backend API"

  endpoint_configuration {
    types = ["REGIONAL"]
  }

  tags = { Name = "${local.project}-api" }
}

resource "aws_api_gateway_resource" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photos.id
  parent_id   = aws_api_gateway_rest_api.photos.root_resource_id
  path_part   = "photos"
}

resource "aws_api_gateway_resource" "photo_id" {
  rest_api_id = aws_api_gateway_rest_api.photos.id
  parent_id   = aws_api_gateway_resource.photos.id
  path_part   = "{photoId}"
}

resource "aws_api_gateway_resource" "like" {
  rest_api_id = aws_api_gateway_rest_api.photos.id
  parent_id   = aws_api_gateway_resource.photo_id.id
  path_part   = "like"
}

resource "aws_api_gateway_method" "list_photos" {
  rest_api_id   = aws_api_gateway_rest_api.photos.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "GET"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "create_photo" {
  rest_api_id   = aws_api_gateway_rest_api.photos.id
  resource_id   = aws_api_gateway_resource.photos.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_method" "like_photo" {
  rest_api_id   = aws_api_gateway_rest_api.photos.id
  resource_id   = aws_api_gateway_resource.like.id
  http_method   = "POST"
  authorization = "NONE"
}

resource "aws_api_gateway_integration" "list_photos" {
  rest_api_id             = aws_api_gateway_rest_api.photos.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.list_photos.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.list.invoke_arn
}

resource "aws_api_gateway_integration" "create_photo" {
  rest_api_id             = aws_api_gateway_rest_api.photos.id
  resource_id             = aws_api_gateway_resource.photos.id
  http_method             = aws_api_gateway_method.create_photo.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.upload.invoke_arn
}

resource "aws_api_gateway_integration" "like_photo" {
  rest_api_id             = aws_api_gateway_rest_api.photos.id
  resource_id             = aws_api_gateway_resource.like.id
  http_method             = aws_api_gateway_method.like_photo.http_method
  integration_http_method = "POST"
  type                    = "AWS_PROXY"
  uri                     = aws_lambda_function.like.invoke_arn
}

resource "aws_lambda_permission" "list_photos" {
  statement_id  = "AllowApiGatewayInvokeList"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.list.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photos.execution_arn}/*/*"
}

resource "aws_lambda_permission" "create_photo" {
  statement_id  = "AllowApiGatewayInvokeUpload"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.upload.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photos.execution_arn}/*/*"
}

resource "aws_lambda_permission" "like_photo" {
  statement_id  = "AllowApiGatewayInvokeLike"
  action        = "lambda:InvokeFunction"
  function_name = aws_lambda_function.like.function_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_api_gateway_rest_api.photos.execution_arn}/*/*"
}

resource "aws_api_gateway_deployment" "photos" {
  rest_api_id = aws_api_gateway_rest_api.photos.id

  triggers = {
    redeployment = sha1(jsonencode([
      aws_api_gateway_resource.photos.id,
      aws_api_gateway_resource.photo_id.id,
      aws_api_gateway_resource.like.id,
      aws_api_gateway_method.list_photos.id,
      aws_api_gateway_method.create_photo.id,
      aws_api_gateway_method.like_photo.id,
      aws_api_gateway_integration.list_photos.id,
      aws_api_gateway_integration.create_photo.id,
      aws_api_gateway_integration.like_photo.id,
    ]))
  }

  lifecycle {
    create_before_destroy = true
  }

  depends_on = [
    aws_api_gateway_integration.list_photos,
    aws_api_gateway_integration.create_photo,
    aws_api_gateway_integration.like_photo,
  ]
}

resource "aws_api_gateway_stage" "photos" {
  rest_api_id   = aws_api_gateway_rest_api.photos.id
  deployment_id = aws_api_gateway_deployment.photos.id
  stage_name    = "prod"

  tags = { Name = "${local.project}-api-prod" }
}
