variable "target_group_arn" {
  description = "ARN of the target group"
  type        = string
  default     = null
}

variable "target_id" {
  description = "ID of the target (instance ID, IP address, Lambda ARN)"
  type        = string
  default     = null
}

variable "port" {
  description = "Port on which targets receive traffic"
  type        = number
  default     = null
}

variable "availability_zone" {
  description = "Availability zone for the target IP address"
  type        = string
  default     = null
}

variable "lambda_permission" {
  description = "Lambda permission configuration"
  type        = map(any)
  default     = {}
}
