# Redis Key Transfer Timer Function

A .NET 10 isolated Azure Function that copies matching keys from a source Redis database to a destination Redis database. It preserves key values and TTLs. Source keys remain unchanged.

## Features

- Runs on a configurable timer schedule.
- Previews matching keys before copying.
- Copies keys using Redis `DUMP` and `RESTORE`.
- Preserves remaining TTLs.
- Skips destination keys that already exist by default.
- Logs transfer counts without logging key names.

## Configuration

Set these values in Azure Function App settings, or in `local.settings.json` for local development.

| Setting | Purpose |
| --- | --- |
| `TRANSFER_SCHEDULE` | Timer schedule in NCRONTAB format. Default: `0 */15 * * * *` (every 15 minutes). |
| `TRANSFER_MATCH` | Redis glob pattern for keys to copy. Default: `*reset*`. Set to `*` to match all keys. |
| `TRANSFER_EXECUTE` | Set to `false` for preview mode; set to `true` to copy keys. |
| `TRANSFER_REPLACE_EXISTING` | Set to `true` to replace keys already in the destination. Default: `false`. |
| `SOURCE_REDIS_HOST` | Source Redis hostname. |
| `SOURCE_REDIS_PORT` | Source Redis TLS port. Default: `6380`. |
| `SOURCE_REDIS_DATABASE` | Source database number. |
| `SOURCE_REDIS_USERNAME` | Optional Redis ACL username. |
| `SOURCE_REDIS_PASSWORD` | Source Redis password or access key. |
| `TARGET_REDIS_HOST` | Destination Redis hostname. |
| `TARGET_REDIS_PORT` | Destination Redis TLS port. Default: `6380`. |
| `TARGET_REDIS_DATABASE` | Destination database number. |
| `TARGET_REDIS_USERNAME` | Optional Redis ACL username. |
| `TARGET_REDIS_PASSWORD` | Destination Redis password or access key. |
| `AzureWebJobsStorage` | Storage connection used by the Azure Functions timer trigger. |

The Redis connections use TLS. Both Redis instances must support the configured database numbers and be reachable from the Function App. Redis Cluster supports only database 0.

## Run locally

1. Install the .NET 10 SDK, Azure Functions Core Tools v4, and Azurite, or configure `AzureWebJobsStorage` to use an Azure Storage account.
2. Copy `local.settings.json.example` to `local.settings.json`.
3. Fill in the source and destination Redis hostnames and credentials.
4. Keep `TRANSFER_EXECUTE` set to `false` and start the function to review the preview counts.
5. Set `TRANSFER_EXECUTE` to `true` when you are ready to copy keys.
6. Start the function with Azure Functions Core Tools:

   ```bash
   func start
