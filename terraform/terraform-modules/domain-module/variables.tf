# --- Naming / Context ---

variable "service_name" {
  description = "Short name for this service (e.g. sample-orders). Used in resource names."
  type        = string
}

variable "environment" {
  description = "Deployment environment (dev, qua, prod)"
  type        = string
}

# --- Networking ---

variable "vpc_name" {
  description = "Name tag of the VPC to deploy into"
  type        = string
}

variable "internal" {
  description = "Whether the ALB is internal (true) or internet-facing (false)"
  type        = bool
  default     = false
}

# --- DNS / TLS ---

variable "certificate_domain" {
  description = "Domain name of the ACM certificate (e.g. *.example.com)"
  type        = string
}

variable "hosted_zone_name" {
  description = "Route53 hosted zone name (e.g. example.com)"
  type        = string
}

variable "dns_subdomain" {
  description = "Subdomain for the Route53 A record (e.g. sample-orders-dev)"
  type        = string
}

variable "create_route53_record" {
  description = "Whether to create a Route53 DNS record pointing to the ALB"
  type        = bool
  default     = true
}

# --- ECS Cluster ---

variable "ecs_cluster_arn" {
  description = "ARN of the ECS cluster"
  type        = string
}

# --- Container ---

variable "container_image" {
  description = "Full ECR image URI with tag (e.g. 123456789.dkr.ecr.us-east-1.amazonaws.com/app:sha)"
  type        = string
}

variable "container_port" {
  description = "Port the container listens on"
  type        = number
  default     = 8080
}

variable "cpu" {
  description = "Task CPU units (256, 512, 1024, 2048, 4096)"
  type        = number
  default     = 512
}

variable "memory" {
  description = "Task memory in MiB"
  type        = number
  default     = 1024
}

variable "desired_count" {
  description = "Desired number of running tasks"
  type        = number
  default     = 1
}

variable "health_check_path" {
  description = "ALB health check path"
  type        = string
  default     = "/health"
}

variable "log_retention_days" {
  description = "CloudWatch log group retention period in days"
  type        = number
  default     = 30
}

variable "enable_execute_command" {
  description = "Whether to enable ECS Exec for interactive debugging"
  type        = bool
  default     = false
}

variable "container_environment" {
  description = "Map of environment variables to inject into the container"
  type        = map(string)
  default     = {}
}

variable "container_secrets" {
  description = "List of Secrets Manager references: [{name, valueFrom}]"
  type = list(object({
    name      = string
    valueFrom = string
  }))
  default = []
}

# --- IAM ---

variable "permissions_boundary_arn" {
  description = "ARN of the IAM permissions boundary to attach to created roles (optional)"
  type        = string
  default     = null
}

variable "github_oidc_provider_arn" {
  description = "ARN of the GitHub Actions OIDC provider for the infrastructure role (optional)"
  type        = string
  default     = null
}

variable "github_org" {
  description = "GitHub organization name (used for OIDC trust)"
  type        = string
  default     = ""
}

variable "github_repo" {
  description = "GitHub repository name (used for OIDC trust)"
  type        = string
  default     = ""
}

variable "infrastructure_role_trusted_arns" {
  description = "IAM ARNs allowed to assume the infrastructure role (optional, e.g. CI user ARNs)"
  type        = list(string)
  default     = null
}

variable "service_role_policy_statements" {
  description = "Additional IAM policy statements to attach to the service role"
  type        = any
  default     = []
}

variable "task_execution_role_policy_statements" {
  description = "Additional IAM policy statements to attach to the task execution role"
  type        = any
  default     = []
}

variable "task_role_policy_statements" {
  description = "Additional IAM policy statements to attach to the task role"
  type        = any
  default     = []
}

variable "infrastructure_role_policy_statements" {
  description = "Additional IAM policy statements to attach to the infrastructure role"
  type        = any
  default     = []
}

variable "sqs_queue_arns" {
  description = "SQS queue ARNs the task role may consume from"
  type        = list(string)
  default     = []
}

variable "event_bus_arns" {
  description = "EventBridge bus ARNs the task role may publish to"
  type        = list(string)
  default     = []
}

variable "kms_key_arns" {
  description = "KMS key ARNs the task execution role may use for decryption"
  type        = list(string)
  default     = []
}

variable "secret_arns" {
  description = "Specific Secrets Manager ARNs the task execution role may read (defaults to environment/service/* pattern)"
  type        = list(string)
  default     = []
}

variable "tags" {
  description = "Resource tags"
  type        = map(string)
  default     = {}
}
