variable "service_name" {
  description = "Name of the service that owns this integration"
  type        = string
}

variable "environment" {
  description = "Deployment environment (dev, qua, prod)"
  type        = string
}

variable "event_bus_name" {
  description = "Name of the EventBridge event bus"
  type        = string
  default     = "default"
}

variable "event_subscriptions" {
  description = "List of EventBridge detail-type values this service subscribes to"
  type        = list(string)
}

variable "event_source" {
  description = "EventBridge source value to filter on (null skips source filtering)"
  type        = string
  default     = null
}

variable "filter_by_environment" {
  description = "When true, adds detail.environment filter to the event pattern"
  type        = bool
  default     = false
}

variable "kms_key_arn" {
  description = "ARN of the KMS key for SQS encryption (null uses AWS-managed key)"
  type        = string
  default     = null
}

variable "message_retention_seconds" {
  description = "Number of seconds SQS retains a message"
  type        = number
  default     = 1209600
}

variable "dlq_message_retention_seconds" {
  description = "Number of seconds the DLQ retains a message"
  type        = number
  default     = 1209600
}

variable "visibility_timeout_seconds" {
  description = "Visibility timeout for messages in seconds"
  type        = number
  default     = 300
}

variable "max_receive_count" {
  description = "Number of receives before a message is moved to the DLQ"
  type        = number
  default     = 5
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
