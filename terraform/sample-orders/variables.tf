variable "project_name" {
  description = "Short project name used in resource tags (e.g. modular-template)"
  type        = string
  default     = "modular-template"
}

variable "environment" {
  description = "Deployment environment (dev, qua, prod)"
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

variable "vpc_name" {
  description = "Name tag of the VPC to deploy into"
  type        = string
}

variable "certificate_domain" {
  description = "Domain name of the ACM certificate (e.g. *.example.com)"
  type        = string
}

variable "hosted_zone_name" {
  description = "Route53 hosted zone name (e.g. example.com)"
  type        = string
}

variable "event_subscriptions" {
  description = "EventBridge detail-type values this service subscribes to. Must match [EventDetailType] attributes and RegisterHandlers() strings exactly."
  type        = list(string)
  default     = ["mt.sampleSales.productCreated", "mt.sampleSales.productUpdated", "mt.sampleShipments.shipmentDispatched", "mt.sampleShipments.shipmentDelivered"]
}

variable "event_source" {
  description = "EventBridge source filter (null disables source filtering)"
  type        = string
  default     = null
}

variable "container_image" {
  description = "Full ECR image URI with tag (e.g. 123456789.dkr.ecr.us-east-1.amazonaws.com/modular-api-sampleorders:sha)"
  type        = string
}

variable "cpu" {
  description = "ECS task CPU units"
  type        = number
  default     = 512
}

variable "memory" {
  description = "ECS task memory in MiB"
  type        = number
  default     = 1024
}

variable "desired_count" {
  description = "Desired number of running ECS tasks"
  type        = number
  default     = 1
}

variable "log_retention_days" {
  description = "CloudWatch log group retention period in days"
  type        = number
  default     = 30
}

variable "github_oidc_provider_arn" {
  description = "ARN of the GitHub Actions OIDC provider (optional, for the CI/CD IAM role)"
  type        = string
  default     = null
}

variable "github_org" {
  description = "GitHub organization name (used for OIDC trust on the infrastructure role)"
  type        = string
  default     = ""
}

variable "github_repo" {
  description = "GitHub repository name (used for OIDC trust on the infrastructure role)"
  type        = string
  default     = ""
}
