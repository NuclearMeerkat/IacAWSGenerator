resource "aws_apigatewayv2_api" "api" {
  name          = "${local.name_prefix}-api"
  protocol_type = "HTTP"

  cors_configuration {
    allow_origins = ["*"]
    allow_methods = ["GET", "POST", "DELETE", "OPTIONS"]
    allow_headers = ["Authorization", "Content-Type"]
    max_age       = 300
  }
}

resource "aws_apigatewayv2_authorizer" "cognito" {
  api_id           = aws_apigatewayv2_api.api.id
  authorizer_type  = "JWT"
  identity_sources = ["$request.header.Authorization"]
  name             = "cognito"

  jwt_configuration {
    audience = [aws_cognito_user_pool_client.mobile.id]
    issuer   = "https://${aws_cognito_user_pool.users.endpoint}"
  }
}

locals {
  api_routes = {
    upload_url = {
      route_key   = "POST /photos/upload-url"
      lambda_arn  = aws_lambda_function.upload_url.invoke_arn
      lambda_name = aws_lambda_function.upload_url.function_name
    }
    list_photos = {
      route_key   = "GET /photos"
      lambda_arn  = aws_lambda_function.list_photos.invoke_arn
      lambda_name = aws_lambda_function.list_photos.function_name
    }
    photo_detail = {
      route_key   = "GET /photos/{photoId}"
      lambda_arn  = aws_lambda_function.photo_detail.invoke_arn
      lambda_name = aws_lambda_function.photo_detail.function_name
    }
    like = {
      route_key   = "POST /photos/{photoId}/like"
      lambda_arn  = aws_lambda_function.like.invoke_arn
      lambda_name = aws_lambda_function.like.function_name
    }
    unlike = {
      route_key   = "DELETE /photos/{photoId}/like"
      lambda_arn  = aws_lambda_function.like.invoke_arn
      lambda_name = aws_lambda_function.like.function_name
    }
  }
}

resource "aws_apigatewayv2_integration" "routes" {
  for_each               = local.api_routes
  api_id                 = aws_apigatewayv2_api.api.id
  integration_type       = "AWS_PROXY"
  integration_uri        = each.value.lambda_arn
  payload_format_version = "2.0"
}

resource "aws_apigatewayv2_route" "routes" {
  for_each           = local.api_routes
  api_id             = aws_apigatewayv2_api.api.id
  route_key          = each.value.route_key
  target             = "integrations/${aws_apigatewayv2_integration.routes[each.key].id}"
  authorization_type = "JWT"
  authorizer_id      = aws_apigatewayv2_authorizer.cognito.id
}

resource "aws_apigatewayv2_stage" "default" {
  api_id      = aws_apigatewayv2_api.api.id
  name        = "$default"
  auto_deploy = true
}

resource "aws_lambda_permission" "api" {
  for_each      = local.api_routes
  statement_id  = "AllowAPIGateway-${each.key}"
  action        = "lambda:InvokeFunction"
  function_name = each.value.lambda_name
  principal     = "apigateway.amazonaws.com"
  source_arn    = "${aws_apigatewayv2_api.api.execution_arn}/*/*"
}
