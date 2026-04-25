variable "project_name" {
  description = "Short project name used as a prefix for all resources (e.g. modular-template)"
  type        = string
}

variable "environment" {
  description = "Deployment environment (dev, itg, qua, pro)"
  type        = string
}

variable "aws_region" {
  description = "AWS region"
  type        = string
  default     = "us-east-1"
}

variable "service_names" {
  description = "List of service names — used to pre-create CloudWatch log groups"
  type        = list(string)
  default     = ["sample-orders", "sample-sales"]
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
  default     = ["modular-api-sampleorders", "modular-api-samplesales"]
}

variable "tags" {
  description = "Additional resource tags merged with defaults"
  type        = map(string)
  default     = {}
}
