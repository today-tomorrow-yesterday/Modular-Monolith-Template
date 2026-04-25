terraform {
  required_version = ">= 1.5"

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
  }

  backend "s3" {
    # Populated via -backend-config flags during `terraform init`
    # Example:
    #   terraform init \
    #     -backend-config="bucket=my-tf-state" \
    #     -backend-config="key=core/terraform.tfstate" \
    #     -backend-config="region=us-east-1" \
    #     -backend-config="dynamodb_table=terraform-state-lock"
  }
}

provider "aws" {
  region = var.aws_region
}
