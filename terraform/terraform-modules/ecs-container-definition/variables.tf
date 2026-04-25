variable "name" {
  description = "Name of the container"
  type        = string
  default     = null
}

variable "image" {
  description = "Docker image URI"
  type        = string
  default     = null
}

variable "cpu" {
  description = "CPU units to reserve for the container"
  type        = number
  default     = null
}

variable "memory" {
  description = "Hard memory limit in MiB"
  type        = number
  default     = null
}

variable "memoryReservation" {
  description = "Soft memory limit in MiB"
  type        = number
  default     = null
}

variable "essential" {
  description = "Whether the container is essential"
  type        = bool
  default     = null
}

variable "command" {
  description = "Command passed to the container"
  type        = list(string)
  default     = null
}

variable "entrypoint" {
  description = "Entry point for the container"
  type        = list(string)
  default     = []
}

variable "environment" {
  description = "Environment variables"
  type = list(object({
    name  = string
    value = string
  }))
  default = []
}

variable "secrets" {
  description = "Secrets from SSM/Secrets Manager"
  type = list(object({
    name      = string
    valueFrom = string
  }))
  default = null
}

variable "portMappings" {
  description = "Port mappings for the container"
  type = list(object({
    appProtocol        = optional(string)
    containerPort      = optional(number)
    containerPortRange = optional(string)
    hostPort           = optional(number)
    name               = optional(string)
    protocol           = optional(string)
  }))
  default = null
}

variable "mountPoints" {
  description = "Mount points for data volumes"
  type = list(object({
    containerPath = optional(string)
    readOnly      = optional(bool)
    sourceVolume  = optional(string)
  }))
  default = []
}

variable "logConfiguration" {
  description = "Log configuration for the container"
  type = object({
    logDriver = optional(string)
    options   = optional(map(string))
    secretOptions = optional(list(object({
      name      = string
      valueFrom = string
    })))
  })
  default = {}
}

variable "healthCheck" {
  description = "Container health check configuration"
  type = object({
    command     = optional(list(string), [])
    interval    = optional(number, 30)
    retries     = optional(number, 3)
    startPeriod = optional(number)
    timeout     = optional(number, 5)
  })
  default = null
}

variable "privileged" {
  description = "Whether the container runs with elevated privileges"
  type        = bool
  default     = false
}

variable "readonlyRootFilesystem" {
  description = "Whether the container has read-only access to its root filesystem"
  type        = bool
  default     = false
}

variable "user" {
  description = "User to run as inside the container"
  type        = string
  default     = null
}

variable "workingDirectory" {
  description = "Working directory for commands"
  type        = string
  default     = null
}

variable "hostname" {
  description = "Hostname for the container"
  type        = string
  default     = null
}

variable "startTimeout" {
  description = "Seconds to wait before giving up on dependency resolution"
  type        = number
  default     = 30
}

variable "stopTimeout" {
  description = "Seconds to wait before forcefully killing the container"
  type        = number
  default     = 120
}

variable "dependsOn" {
  type = list(object({
    condition     = string
    containerName = string
  }))
  default = null
}

variable "disableNetworking" {
  type    = bool
  default = null
}

variable "dnsSearchDomains" {
  type    = list(string)
  default = null
}

variable "dnsServers" {
  type    = list(string)
  default = null
}

variable "dockerLabels" {
  type    = map(string)
  default = null
}

variable "dockerSecurityOptions" {
  type    = list(string)
  default = null
}

variable "enable_execute_command" {
  type    = bool
  default = false
}

variable "environmentFiles" {
  type = list(object({
    value = string
    type  = string
  }))
  default = []
}

variable "extraHosts" {
  type = list(object({
    hostname  = string
    ipAddress = string
  }))
  default = null
}

variable "firelensConfiguration" {
  type = object({
    options = optional(map(string))
    type    = optional(string)
  })
  default = null
}

variable "interactive" {
  type    = bool
  default = false
}

variable "links" {
  type    = list(string)
  default = null
}

variable "linuxParameters" {
  type = object({
    capabilities = optional(object({
      add  = optional(list(string))
      drop = optional(list(string))
    }))
    devices = optional(list(object({
      containerPath = optional(string)
      hostPath      = optional(string)
      permissions   = optional(list(string))
    })))
    initProcessEnabled = optional(bool, false)
    maxSwap            = optional(number)
    sharedMemorySize   = optional(number)
    swappiness         = optional(number)
    tmpfs = optional(list(object({
      containerPath = string
      mountOptions  = optional(list(string))
      size          = number
    })))
  })
  default = {
    initProcessEnabled = false
  }
}

variable "pseudoTerminal" {
  type    = bool
  default = false
}

variable "repositoryCredentials" {
  type = object({
    credentialsParameter = optional(string)
  })
  default = null
}

variable "resourceRequirements" {
  type = list(object({
    type  = string
    value = string
  }))
  default = null
}

variable "restartPolicy" {
  type = object({
    enabled              = optional(bool, true)
    ignoredExitCodes     = optional(list(number), [])
    restartAttemptPeriod = optional(number)
  })
  default = {
    enabled = true
  }
}

variable "systemControls" {
  type = list(object({
    namespace = optional(string)
    value     = optional(string)
  }))
  default = []
}

variable "ulimits" {
  type = list(object({
    hardLimit = number
    name      = string
    softLimit = number
  }))
  default = null
}

variable "versionConsistency" {
  type    = string
  default = "disabled"
}

variable "volumesFrom" {
  type = list(object({
    readOnly        = optional(bool)
    sourceContainer = optional(string)
  }))
  default = []
}

variable "tags" {
  type    = map(string)
  default = {}
}
