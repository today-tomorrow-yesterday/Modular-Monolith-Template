variable "name" {
  description = "Name of the ECS service"
  type        = string
}

variable "cluster" {
  description = "ARN of the ECS cluster"
  type        = string
  default     = null
}

variable "launch_type" {
  description = "Launch type: EC2, FARGATE, or EXTERNAL"
  type        = string
  default     = "FARGATE"

  validation {
    condition     = contains(["EC2", "FARGATE", "EXTERNAL"], var.launch_type)
    error_message = "launch_type must be EC2, FARGATE, or EXTERNAL."
  }
}

variable "desired_count" {
  description = "Number of task instances to keep running"
  type        = number
  default     = 1
}

variable "task_definition" {
  description = "Family:revision or full ARN of the task definition"
  type        = string
  default     = null
}

variable "network_configuration" {
  description = "Network configuration for the service"
  type = object({
    subnets          = list(string)
    security_groups  = optional(list(string), [])
    assign_public_ip = optional(bool, false)
  })
  default = null
}

variable "load_balancer" {
  description = "Load balancer configuration"
  type = object({
    container_name   = string
    container_port   = number
    elb_name         = optional(string)
    target_group_arn = optional(string)
  })
  default = null
}

variable "deployment_circuit_breaker" {
  description = "Deployment circuit breaker configuration"
  type = object({
    enable   = bool
    rollback = bool
  })
  default = {
    enable   = true
    rollback = true
  }
}

variable "health_check_grace_period_seconds" {
  description = "Seconds to ignore failing health checks on newly instantiated tasks"
  type        = number
  default     = 60
}

variable "availability_zone_rebalancing" {
  description = "Whether to auto-rebalance tasks across AZs. ENABLED or DISABLED."
  type        = string
  default     = "ENABLED"
}

variable "deployment_maximum_percent" {
  description = "Upper limit of running tasks during deployment as a percentage of desired_count"
  type        = number
  default     = 200
}

variable "deployment_minimum_healthy_percent" {
  description = "Lower limit of running healthy tasks during deployment as a percentage of desired_count"
  type        = number
  default     = 100
}

variable "enable_ecs_managed_tags" {
  description = "Whether to enable ECS managed tags"
  type        = bool
  default     = true
}

variable "enable_execute_command" {
  description = "Whether to enable ECS Exec"
  type        = bool
  default     = false
}

variable "force_delete" {
  description = "Delete service even if not scaled to zero"
  type        = bool
  default     = null
}

variable "force_new_deployment" {
  description = "Force a new task deployment"
  type        = bool
  default     = true
}

variable "wait_for_steady_state" {
  description = "Wait for the service to reach a steady state"
  type        = bool
  default     = null
}

variable "iam_role" {
  description = "ARN of the IAM role for ECS to call the load balancer"
  type        = string
  default     = null
}

variable "alarms" {
  description = "CloudWatch alarm configuration for rollback"
  type = object({
    alarm_names = list(string)
    enable      = optional(bool, true)
    rollback    = optional(bool, true)
  })
  default = null
}

variable "capacity_provider_strategy" {
  description = "Capacity provider strategies"
  type = map(object({
    base              = optional(number)
    capacity_provider = string
    weight            = optional(number)
  }))
  default = null
}

variable "deployment_controller" {
  description = "Deployment controller configuration"
  type = object({
    type = optional(string)
  })
  default = null
}

variable "ordered_placement_strategy" {
  description = "Ordered placement strategy rules"
  type = map(object({
    field = optional(string)
    type  = string
  }))
  default = null
}

variable "placement_constraints" {
  description = "Placement constraints for task placement"
  type = map(object({
    expression = optional(string)
    type       = string
  }))
  default = null
}

variable "platform_version" {
  description = "Fargate platform version"
  type        = string
  default     = null
}

variable "propagate_tags" {
  description = "Whether to propagate tags from task definition or service"
  type        = string
  default     = null
}

variable "scheduling_strategy" {
  description = "Scheduling strategy: REPLICA or DAEMON"
  type        = string
  default     = null
}

variable "service_registries" {
  description = "Service discovery registry configuration"
  type = object({
    container_name = optional(string)
    container_port = optional(number)
    port           = optional(number)
    registry_arn   = string
  })
  default = null
}

variable "triggers" {
  description = "Map of keys and values that trigger in-place redeployment when changed"
  type        = map(string)
  default     = null
}

variable "volume_configurations" {
  description = "Volume configurations for managed EBS volumes"
  type = map(object({
    name = string
    managed_ebs_volume = object({
      encrypted        = optional(bool)
      file_system_type = optional(string)
      iops             = optional(number)
      kms_key_id       = optional(string)
      role_arn         = optional(string)
      size_in_gb       = optional(number)
      snapshot_id      = optional(string)
      tag_specifications = optional(list(object({
        propagate_tags = optional(string, "TASK_DEFINITION")
        resource_type  = string
        tags           = optional(map(string))
      })))
      throughput  = optional(number)
      volume_type = optional(string)
    })
  }))
  default = null
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
