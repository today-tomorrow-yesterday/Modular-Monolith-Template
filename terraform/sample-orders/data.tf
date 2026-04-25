data "aws_caller_identity" "current" {}
data "aws_region" "current" {}

data "terraform_remote_state" "core" {
  backend = "s3"
  config = {
    bucket         = var.state_bucket
    key            = "core/${var.environment}/terraform.tfstate"
    region         = var.aws_region
    dynamodb_table = var.state_lock_table
  }
}

data "terraform_remote_state" "database" {
  backend = "s3"
  config = {
    bucket         = var.state_bucket
    key            = "core-database/${var.environment}/terraform.tfstate"
    region         = var.aws_region
    dynamodb_table = var.state_lock_table
  }
}

data "aws_secretsmanager_secret_version" "db" {
  secret_id = data.terraform_remote_state.database.outputs.master_user_secret_arn
}
