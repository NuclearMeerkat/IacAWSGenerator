resource "tls_private_key" "cloudfront_signer" {
  algorithm = "RSA"
  rsa_bits  = 2048
}

resource "aws_ssm_parameter" "cloudfront_signing_key" {
  name  = "/${local.project}/cloudfront-signing-key"
  type  = "SecureString"
  value = tls_private_key.cloudfront_signer.private_key_pem

  tags = {
    Name = "${local.project}-cloudfront-signing-key"
  }
}

resource "aws_cloudfront_public_key" "photos" {
  name        = "${local.project}-signed-url-key"
  comment     = "Key used to sign CloudFront URLs for photo delivery"
  encoded_key = tls_private_key.cloudfront_signer.public_key_pem
}

resource "aws_cloudfront_key_group" "photos" {
  name  = "${local.project}-signed-url-keys"
  items = [aws_cloudfront_public_key.photos.id]
}

resource "aws_cloudfront_origin_access_control" "photos" {
  name                              = "${local.project}-uploads-oac"
  description                       = "OAC for the private photo uploads bucket"
  origin_access_control_origin_type = "s3"
  signing_behavior                  = "always"
  signing_protocol                  = "sigv4"
}

data "aws_cloudfront_cache_policy" "optimized" {
  name = "Managed-CachingOptimized"
}

resource "aws_cloudfront_distribution" "images" {
  enabled         = true
  is_ipv6_enabled = true
  comment         = "${local.project} image delivery"
  price_class     = "PriceClass_100"

  origin {
    domain_name              = aws_s3_bucket.uploads.bucket_regional_domain_name
    origin_id                = "s3-uploads"
    origin_access_control_id = aws_cloudfront_origin_access_control.photos.id
  }

  default_cache_behavior {
    target_origin_id       = "s3-uploads"
    viewer_protocol_policy = "redirect-to-https"
    allowed_methods        = ["GET", "HEAD"]
    cached_methods         = ["GET", "HEAD"]
    compress               = true
    cache_policy_id        = data.aws_cloudfront_cache_policy.optimized.id
    trusted_key_groups     = [aws_cloudfront_key_group.photos.id]
  }

  restrictions {
    geo_restriction {
      restriction_type = "none"
    }
  }

  viewer_certificate {
    cloudfront_default_certificate = true
  }

  tags = {
    Name = "${local.project}-images"
  }
}

resource "aws_s3_bucket_policy" "uploads" {
  bucket = aws_s3_bucket.uploads.id

  policy = jsonencode({
    Version = "2012-10-17"
    Statement = [
      {
        Sid       = "AllowCloudFrontServicePrincipalReadOnly"
        Effect    = "Allow"
        Principal = { Service = "cloudfront.amazonaws.com" }
        Action    = "s3:GetObject"
        Resource  = "${aws_s3_bucket.uploads.arn}/*"
        Condition = {
          StringEquals = {
            "AWS:SourceArn" = aws_cloudfront_distribution.images.arn
          }
        }
      }
    ]
  })
}
