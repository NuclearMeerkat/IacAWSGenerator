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

variable "region" {
  description = "AWS region for the photo-sharing backend"
  type        = string
  default     = "us-east-1"
}

provider "aws" {
  region = var.region

  default_tags {
    tags = {
      Project = "photo-share"
    }
  }
}

data "aws_caller_identity" "current" {}

locals {
  project     = "photo-share"
  table_name  = "${local.project}-photos"
  bucket_name = "${local.project}-photos-${data.aws_caller_identity.current.account_id}"

  lambda_names = {
    create_upload = "${local.project}-create-upload"
    list_photos   = "${local.project}-list-photos"
    like_photo    = "${local.project}-like-photo"
  }
}
