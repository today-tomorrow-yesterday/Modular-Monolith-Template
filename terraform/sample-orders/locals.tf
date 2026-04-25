locals {
  db_secret = jsondecode(data.aws_secretsmanager_secret_version.db.secret_string)

  db_connection_string = join(";", [
    "Host=${data.terraform_remote_state.database.outputs.cluster_endpoint}",
    "Port=${data.terraform_remote_state.database.outputs.port}",
    "Database=${data.terraform_remote_state.database.outputs.database_name}",
    "Username=${local.db_secret.username}",
    "Password=${local.db_secret.password}"
  ])

  event_bus_arn  = "arn:aws:events:${var.aws_region}:${data.aws_caller_identity.current.account_id}:event-bus/${var.event_bus_name}"
  log_group_name = data.terraform_remote_state.core.outputs.service_log_group_names["sample-orders"]

  tags = {
    Project     = "modular-template"
    Environment = var.environment
    Service     = "sample-orders"
    ManagedBy   = "terraform"
  }
}
