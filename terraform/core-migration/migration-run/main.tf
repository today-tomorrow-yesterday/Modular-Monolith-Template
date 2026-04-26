locals {
  # Hash of all EF migration files across all modules — only reruns when a migration is added
  migrations_hash = sha1(join(",", [
    for f in sort(fileset("${local.repo_root}src", "**/Migrations/*.cs")) :
    filesha1("${local.repo_root}src/${f}")
  ]))
}

resource "null_resource" "run_migrations" {
  triggers = {
    migrations_hash = local.migrations_hash
  }

  provisioner "local-exec" {
    working_dir = local.repo_root

    command = <<-EOT
      dotnet ef database update \
        --project src/Modules/SampleOrders/Infrastructure \
        --startup-project src/Api/Host.SampleOrders \
        --no-build \
        --context OrdersDbContext

      dotnet ef database update \
        --project src/Modules/SampleSales/Infrastructure \
        --startup-project src/Api/Host.SampleSales \
        --no-build \
        --context SampleDbContext

      dotnet ef database update \
        --project src/Modules/SampleShipments/Infrastructure \
        --startup-project src/Api/Host.SampleShipments \
        --no-build \
        --context ShipmentsDbContext
    EOT

    environment = {
      ENCRYPTION_KEY       = var.encryption_key
      DB_CONNECTION_STRING = local.connection_string
    }
  }
}
