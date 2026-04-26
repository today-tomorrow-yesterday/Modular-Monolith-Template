variable "project_name" {
  description = "Short project name used as a prefix for account-level resources"
  type        = string
}

variable "aws_region" {
  description = "AWS region"
  type        = string
  default     = "us-east-1"
}

variable "domain" {
  description = "Base domain name (e.g. example.com). A wildcard ACM cert and Route53 zone are created for this domain."
  type        = string
}

variable "github_org" {
  description = "GitHub organization name — used in the OIDC trust policy"
  type        = string
}

variable "github_repo" {
  description = "GitHub repository name — used in the OIDC trust policy"
  type        = string
}

variable "tags" {
  description = "Resource tags applied to all shared resources"
  type        = map(string)
  default     = {}
}
