output "name" {
  description = "Name of the container definition"
  value       = var.name
}

output "definition" {
  description = "Container definition map"
  value       = local.container_definition
}
