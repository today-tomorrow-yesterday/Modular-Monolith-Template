project_name         = "REPLACE_WITH_PROJECT_NAME"
environment          = "dev"
aws_region           = "us-east-1"
vpc_cidr             = "10.0.0.0/16"
az_count             = 2
public_subnet_cidrs  = ["10.0.0.0/24", "10.0.1.0/24"]
private_subnet_cidrs = ["10.0.10.0/24", "10.0.11.0/24"]
single_nat_gateway   = true
