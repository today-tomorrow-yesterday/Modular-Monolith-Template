locals {
  db_secret = jsondecode(data.aws_secretsmanager_secret_version.db.secret_string)

  db_connection_string = join(";", [
    "Host=${data.terraform_remote_state.database.outputs.cluster_endpoint}",
    "Port=${data.terraform_remote_state.database.outputs.port}",
    "Database=${data.terraform_remote_state.database.outputs.database_name}",
    "Username=${local.db_secret.username}",
    "Password=${local.db_secret.password}"
  ])

  event_bus_arn = data.terraform_remote_state.core.outputs.event_bus_arn

  tags = {
    Project     = "modular-template"
    Environment = var.environment
    Service     = "sample-shipments"
    ManagedBy   = "terraform"
  }
}
