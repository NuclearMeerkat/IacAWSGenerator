terraform {
  required_version = ">= 1.5.0"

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
  region = "us-east-1"

  default_tags {
    tags = {
      Project = "photo-share"
    }
  }
}

locals {
  name_prefix = "photo-share"

  lambda_functions = {
    upload_url   = "${local.name_prefix}-upload-url"
    list_photos  = "${local.name_prefix}-list-photos"
    photo_detail = "${local.name_prefix}-photo-detail"
    like         = "${local.name_prefix}-like"
  }
}
