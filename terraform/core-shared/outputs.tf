output "zone_id" {
  description = "Route53 hosted zone ID"
  value       = aws_route53_zone.this.zone_id
}

output "nameservers" {
  description = "Route53 nameservers — update your domain registrar to point here"
  value       = aws_route53_zone.this.name_servers
}

output "certificate_arn" {
  description = "ARN of the validated ACM wildcard certificate"
  value       = aws_acm_certificate_validation.wildcard.certificate_arn
}

output "oidc_provider_arn" {
  description = "ARN of the GitHub Actions OIDC provider"
  value       = aws_iam_openid_connect_provider.github.arn
}

output "github_actions_role_arn" {
  description = "ARN of the IAM role GitHub Actions assumes to run Terraform"
  value       = aws_iam_role.github_actions_deploy.arn
}
