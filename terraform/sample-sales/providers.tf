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
  }
}

provider "aws" {
  region = var.aws_region
}
