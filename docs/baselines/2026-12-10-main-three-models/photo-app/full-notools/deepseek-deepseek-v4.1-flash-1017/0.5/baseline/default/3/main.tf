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
      Project = "photo-sharing"
    }
  }
}

data "aws_caller_identity" "current" {}

locals {
  name_prefix = "photo-sharing"
  account_id  = data.aws_caller_identity.current.account_id
}
