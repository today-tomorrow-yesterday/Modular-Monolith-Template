# Store the full Npgsql connection string (including password) in Secrets Manager
# so ECS injects it at runtime rather than embedding it as a plaintext env var.
# The task execution role already has GetSecretValue on ${environment}/sample-shipments/*.

resource "aws_secretsmanager_secret" "db_connection" {
  name                    = "${var.environment}/sample-shipments/db-connection-string"
  recovery_window_in_days = 0

  tags = local.tags
}

resource "aws_secretsmanager_secret_version" "db_connection" {
  secret_id     = aws_secretsmanager_secret.db_connection.id
  secret_string = local.db_connection_string
}
