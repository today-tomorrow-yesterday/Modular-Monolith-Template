locals {
  db_secret = jsondecode(data.aws_secretsmanager_secret_version.db.secret_string)

  _base_connection = join(";", [
    "Host=${data.terraform_remote_state.database.outputs.cluster_endpoint}",
    "Port=${data.terraform_remote_state.database.outputs.port}",
    "Username=${local.db_secret.username}",
    "Password=${local.db_secret.password}"
  ])

  # Each module owns its own Postgres database within the shared Aurora cluster.
  orders_connection_string    = "${local._base_connection};Database=sampleorders"
  sales_connection_string     = "${local._base_connection};Database=samplesales"
  shipments_connection_string = "${local._base_connection};Database=sampleshipments"

  # Repo root, 3 directories above terraform/core-migration/migration-run
  repo_root = "${path.module}/../../../"
}
