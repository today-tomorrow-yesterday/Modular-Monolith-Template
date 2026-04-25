variable "name" {
  description = "Name of the target group"
  type        = string
  default     = null
}

variable "name_prefix" {
  description = "Name prefix — conflicts with name"
  type        = string
  default     = null
}

variable "vpc_id" {
  description = "VPC ID for the target group"
  type        = string
  default     = null
}

variable "port" {
  description = "Port on which targets receive traffic"
  type        = number
  default     = null
}

variable "protocol" {
  description = "Protocol for routing traffic to targets"
  type        = string
  default     = null
}

variable "protocol_version" {
  description = "Protocol version: HTTP1, HTTP2, or GRPC"
  type        = string
  default     = null
}

variable "target_type" {
  description = "Target type: instance, ip, lambda, or alb"
  type        = string
  default     = null
}

variable "health_check" {
  description = "Health check configuration"
  type        = any
  default     = null
}

variable "stickiness" {
  description = "Stickiness configuration"
  type        = any
  default     = null
}

variable "deregistration_delay" {
  description = "Seconds to wait before changing a deregistering target to unused (0-3600)"
  type        = number
  default     = null
}

variable "slow_start" {
  description = "Seconds for targets to warm up (30-900, or 0 to disable)"
  type        = number
  default     = null
}

variable "load_balancing_algorithm_type" {
  description = "Load balancing algorithm: round_robin or least_outstanding_requests"
  type        = string
  default     = null
}

variable "ip_address_type" {
  description = "IP address type when target_type is ip: ipv4 or ipv6"
  type        = string
  default     = null
}

variable "targets" {
  description = "Target group targets"
  type        = any
  default     = {}
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
