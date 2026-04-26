environment      = "prod"
aws_region       = "us-east-1"
state_bucket     = "REPLACE_WITH_YOUR_TF_STATE_BUCKET"
state_lock_table = "terraform-state-lock"
# encryption_key passed via -var flag in CI (never store in tfvars)
