variable "name" {
  description = "Name of the load balancer (max 32 chars)"
  type        = string
  default     = null
}

variable "name_prefix" {
  description = "Name prefix — conflicts with name"
  type        = string
  default     = null
}

variable "internal" {
  description = "Whether the LB is internal"
  type        = bool
  default     = false
}

variable "load_balancer_type" {
  description = "Type of load balancer: application, gateway, or network"
  type        = string
  default     = "application"
}

variable "web_acl_arn" {
  description = "WAF Web ACL ARN to associate with the LB (optional)"
  type        = string
  default     = null
}

variable "subnets" {
  description = "Subnet IDs to attach to the LB"
  type        = list(string)
  default     = null
}

variable "subnet_mapping" {
  description = "Subnet mapping blocks for network load balancer"
  type        = list(map(string))
  default     = []
}

variable "security_groups" {
  description = "Security group IDs (application LB only)"
  type        = list(string)
  default     = null
}

variable "idle_timeout" {
  description = "Idle connection timeout in seconds (application LB only)"
  type        = number
  default     = 60
}

variable "drop_invalid_header_fields" {
  description = "Whether to remove invalid HTTP header fields (application LB only)"
  type        = bool
  default     = true
}

variable "enable_deletion_protection" {
  description = "Whether to prevent accidental deletion via the AWS API"
  type        = bool
  default     = false
}

variable "enable_http2" {
  description = "Whether HTTP/2 is enabled (application LB only)"
  type        = bool
  default     = true
}

variable "ip_address_type" {
  description = "IP address type: ipv4 or dualstack"
  type        = string
  default     = "ipv4"
}

variable "access_logs" {
  description = "Access logging configuration"
  type        = map(string)
  default     = {}
}

variable "desync_mitigation_mode" {
  description = "HTTP desync mitigation mode: monitor, defensive, or strictest"
  type        = string
  default     = "defensive"
}

variable "load_balancer_create_timeout" {
  type    = string
  default = "10m"
}

variable "load_balancer_update_timeout" {
  type    = string
  default = "10m"
}

variable "load_balancer_delete_timeout" {
  type    = string
  default = "10m"
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
