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
      Project = "photo-sharing-app"
    }
  }
}

locals {
  upload_url_function_name  = "photo-app-upload-url"
  list_photos_function_name = "photo-app-list-photos"
  like_photo_function_name  = "photo-app-like-photo"
}
