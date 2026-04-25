variable "family" {
  description = "Unique name for the task definition"
  type        = string
  default     = null
}

variable "container_definitions" {
  description = "JSON-encoded list of container definitions"
  type        = any
  default     = null
}

variable "cpu" {
  description = "CPU units (1024 = 1 vCPU)"
  type        = number
  default     = 1024
}

variable "memory" {
  description = "Memory in MiB"
  type        = number
  default     = 2048
}

variable "network_mode" {
  description = "Docker networking mode. Valid values: none, bridge, awsvpc, host"
  type        = string
  default     = "awsvpc"
}

variable "requires_compatibilities" {
  description = "Set of launch types required by the task"
  type        = list(string)
  default     = ["FARGATE"]
}

variable "execution_role_arn" {
  description = "ARN of the task execution role"
  type        = string
  default     = null
}

variable "task_role_arn" {
  description = "ARN of the task IAM role"
  type        = string
  default     = null
}

variable "runtime_platform" {
  description = "Runtime platform configuration"
  type = object({
    cpu_architecture        = optional(string, "X86_64")
    operating_system_family = optional(string, "LINUX")
  })
  default = {
    operating_system_family = "LINUX"
    cpu_architecture        = "X86_64"
  }
}

variable "ephemeral_storage" {
  description = "Ephemeral storage configuration"
  type = object({
    size_in_gib = number
  })
  default = null
}

variable "enable_fault_injection" {
  description = "Enables fault injection"
  type        = bool
  default     = null
}

variable "ipc_mode" {
  description = "IPC resource namespace"
  type        = string
  default     = null
}

variable "pid_mode" {
  description = "Process namespace"
  type        = string
  default     = null
}

variable "placement_constraints" {
  description = "Task placement constraints"
  type = map(object({
    expression = optional(string)
    type       = string
  }))
  default = null
}

variable "proxy_configuration" {
  description = "App Mesh proxy configuration"
  type = object({
    container_name = string
    properties     = optional(map(string))
    type           = optional(string)
  })
  default = null
}

variable "track_latest" {
  description = "Whether to track the latest ACTIVE task definition"
  type        = bool
  default     = true
}

variable "volumes" {
  description = "Volume configurations"
  type = map(object({
    name                = optional(string)
    host_path           = optional(string)
    configure_at_launch = optional(bool)
    docker_volume_configuration = optional(object({
      autoprovision = optional(bool)
      driver        = optional(string)
      driver_opts   = optional(map(string))
      labels        = optional(map(string))
      scope         = optional(string)
    }))
    efs_volume_configuration = optional(object({
      authorization_config = optional(object({
        access_point_id = optional(string)
        iam             = optional(string)
      }))
      file_system_id          = string
      root_directory          = optional(string)
      transit_encryption      = optional(string)
      transit_encryption_port = optional(number)
    }))
  }))
  default = null
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
