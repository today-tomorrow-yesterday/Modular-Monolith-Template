variable "load_balancer_arn" {
  description = "ARN of the load balancer"
  type        = string
  default     = ""
}

variable "port" {
  description = "Port on which the load balancer listens"
  type        = number
  default     = null
}

variable "protocol" {
  description = "Protocol for client connections: HTTP or HTTPS"
  type        = string
  default     = null
}

variable "certificate_arn" {
  description = "ARN of the SSL certificate (required when protocol is HTTPS)"
  type        = string
  default     = null
}

variable "ssl_policy" {
  description = "SSL policy name for HTTPS listeners"
  type        = string
  default     = "ELBSecurityPolicy-TLS13-1-2-2021-06"
}

variable "default_action" {
  description = "Default action configuration"
  type        = any
  default     = {}
}

variable "target_group_arns" {
  description = "Target group ARNs for key lookups"
  type        = any
  default     = {}
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
