variable "aws_region" {
  description = "AWS region for the backend."
  type        = string
  default     = "us-east-1"
}

variable "project" {
  description = "Project name used as a prefix and in default tags."
  type        = string
  default     = "photo-app"
}
