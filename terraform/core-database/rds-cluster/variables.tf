variable "project_name" {
  description = "Short project name used as a prefix for all resources"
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

variable "vpc_name" {
  description = "Name tag of the VPC to deploy the cluster into"
  type        = string
}

variable "database_name" {
  description = "Name of the initial database to create"
  type        = string
  default     = "app"
}

variable "master_username" {
  description = "Master username for the cluster"
  type        = string
  default     = "postgres"
}

variable "engine_version" {
  description = "Aurora PostgreSQL engine version"
  type        = string
  default     = "16.6"
}

variable "instance_class" {
  description = "RDS instance class (e.g. db.t3.medium, db.r7g.large)"
  type        = string
  default     = "db.t3.medium"
}

variable "reader_count" {
  description = "Number of static reader instances (in addition to the writer)"
  type        = number
  default     = 0
}

variable "reader_autoscaling_enabled" {
  description = "Whether to enable Aurora read replica autoscaling"
  type        = bool
  default     = false
}

variable "reader_max_capacity" {
  description = "Maximum number of Aurora read replicas when autoscaling is enabled"
  type        = number
  default     = 3
}

variable "backup_retention_days" {
  description = "Number of days to retain automated backups"
  type        = number
  default     = 7
}

variable "deletion_protection" {
  description = "Whether to enable deletion protection on the cluster"
  type        = bool
  default     = false
}

variable "tags" {
  description = "Additional resource tags merged with defaults"
  type        = map(string)
  default     = {}
}
