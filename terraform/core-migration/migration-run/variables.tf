variable "environment" {
  description = "Deployment environment (dev, itg, qua, pro)"
  type        = string
}

variable "aws_region" {
  description = "AWS region"
  type        = string
  default     = "us-east-1"
}

variable "state_bucket" {
  description = "S3 bucket containing Terraform remote state files"
  type        = string
}

variable "state_lock_table" {
  description = "DynamoDB table used for Terraform state locking"
  type        = string
  default     = "terraform-state-lock"
}

variable "encryption_key" {
  description = "ENCRYPTION_KEY env var required by the app for AES-256-GCM encrypted columns"
  type        = string
  sensitive   = true
}
