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
  region = "eu-central-1"

  default_tags {
    tags = {
      Project = "order-backend"
    }
  }
}

locals {
  post_function_name     = "order-post"
  consumer_function_name = "order-consumer"
  get_function_name      = "order-get"

  orders_table_name    = "orders"
  receipts_bucket_name = "order-receipts"
  orders_queue_name    = "orders"
  orders_dlq_name      = "orders-dlq"
}
