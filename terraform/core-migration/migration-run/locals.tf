locals {
  db_secret = jsondecode(data.aws_secretsmanager_secret_version.db.secret_string)

  connection_string = join(";", [
    "Host=${data.terraform_remote_state.database.outputs.cluster_endpoint}",
    "Port=${data.terraform_remote_state.database.outputs.port}",
    "Database=${data.terraform_remote_state.database.outputs.database_name}",
    "Username=${local.db_secret.username}",
    "Password=${local.db_secret.password}"
  ])

  # Repo root, 3 directories above terraform/core-migration/migration-run
  repo_root = "${path.module}/../../../"
}
