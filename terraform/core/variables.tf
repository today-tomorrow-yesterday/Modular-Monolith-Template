variable "project_name" {
  description = "Short project name used as a prefix for all resources (e.g. modular-template)"
  type        = string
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

variable "log_retention_days" {
  description = "CloudWatch log group retention period in days"
  type        = number
  default     = 30
}

variable "create_ecr_repos" {
  description = "Whether to create ECR repositories. Set true once (typically dev); other environments use the same repos."
  type        = bool
  default     = false
}

variable "ecr_repository_names" {
  description = "Names of ECR repositories to create (only when create_ecr_repos = true)"
  type        = list(string)
  default     = ["modular-api-sampleorders", "modular-api-samplesales", "modular-api-sampleshipments"]
}

variable "tags" {
  description = "Additional resource tags merged with defaults"
  type        = map(string)
  default     = {}
}
