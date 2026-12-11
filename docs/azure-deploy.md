# Deploying with Azure AI Foundry and Azure AI Search

This guide sets up the `AzureFoundry` provider. Names in `<angle brackets>` are placeholders. Check model names, versions and regional availability in the Foundry model catalog before you deploy, because they change over time.

> Azure AI Foundry was renamed **Microsoft Foundry** in November 2025. The portal is at <https://ai.azure.com>.

## 1. Resource group

```bash
az login
az group create --name <rg> --location <region>
```

## 2. Foundry resource, project and model deployments

You can create the Foundry resource and project in the portal (**Create project**). Or, with the CLI:

```bash
az cognitiveservices account create \
  --name <foundry-resource> --resource-group <rg> --location <region> \
  --kind AIServices --sku S0 --custom-domain <foundry-resource>

az cognitiveservices account deployment create \
  --name <foundry-resource> --resource-group <rg> \
  --deployment-name gpt-4o-mini --model-name gpt-4o-mini --model-version <version> \
  --model-format OpenAI --sku-name GlobalStandard --sku-capacity 10

az cognitiveservices account deployment create \
  --name <foundry-resource> --resource-group <rg> \
  --deployment-name text-embedding-3-small --model-name text-embedding-3-small --model-version <version> \
  --model-format OpenAI --sku-name GlobalStandard --sku-capacity 10
```

The Azure OpenAI endpoint is `https://<foundry-resource>.openai.azure.com/`. The deployment names go into `AzureFoundry:ChatDeployment` and `AzureFoundry:EmbeddingDeployment`.

Optionally, disable key-based access on the resource so that only Microsoft Entra ID works (`disableLocalAuth`). The sample never uses keys.

## 3. Azure AI Search

```bash
az search service create \
  --name <search-service> --resource-group <rg> --location <region> \
  --sku basic --semantic-search free \
  --auth-options aadOrApiKey --aad-auth-failure-mode http401WithBearerChallenge
```

- The semantic ranker needs the Basic tier or higher. If it isn't available, set `AzureFoundry:UseSemanticRanker=false`. Queries will still be hybrid (keyword + vector).
- `Rag.Ingestion` creates or updates the index (`rag-chunks` by default) with an HNSW vector profile, a semantic configuration and a filterable `group_ids` collection.

## 4. Identities and RBAC

Use a managed identity for the hosted API. Use your own account (`az login`) or a pipeline identity for ingestion. `DefaultAzureCredential` picks up either automatically.

| Identity | Scope | Role |
|---|---|---|
| Ingestion | Foundry resource | Cognitive Services OpenAI User |
| Ingestion | Search service | Search Service Contributor (create the index) |
| Ingestion | Search service | Search Index Data Contributor (upload documents) |
| API | Foundry resource | Cognitive Services OpenAI User |
| API | Search service | Search Index Data Reader |

```bash
az role assignment create --assignee <principal-id> \
  --role "Cognitive Services OpenAI User" \
  --scope $(az cognitiveservices account show -n <foundry-resource> -g <rg> --query id -o tsv)

az role assignment create --assignee <principal-id> \
  --role "Search Index Data Reader" \
  --scope $(az search service show -n <search-service> -g <rg> --query id -o tsv)
```

Role assignments can take a few minutes to take effect.

## 5. Ingest

```bash
export AzureFoundry__OpenAIEndpoint=https://<foundry-resource>.openai.azure.com/
export AzureFoundry__SearchEndpoint=https://<search-service>.search.windows.net
dotnet run --project src/Rag.Ingestion -- --provider AzureFoundry
```

## 6. Protect the API with Microsoft Entra ID

1. Register an app for the API and expose a scope (for example `api://<api-client-id>/Ask`).
2. Under **Token configuration**, add the **groups** claim (security groups) to access tokens. The `group_ids` in your documents must use the same values: group object IDs, or names if you configure them that way.
3. Configure the API:
   ```bash
   Authentication__Mode=Entra
   Authentication__Entra__Authority=https://login.microsoftonline.com/<tenant-id>/v2.0
   Authentication__Entra__Audience=api://<api-client-id>
   ```

Users who are members of more than 200 groups get an *overage* indicator instead of a `groups` claim. This sample does not resolve overage through Microsoft Graph; see the README's Limitations section.

## 7. Host the API

Any host that supports .NET 10 and managed identity works, for example Azure App Service or Azure Container Apps:

1. Enable a system-assigned (or user-assigned) managed identity and grant it the API roles from step 4. For a user-assigned identity, set `AzureFoundry__ManagedIdentityClientId`.
2. Set the app settings:
   ```bash
   ASPNETCORE_ENVIRONMENT=Production
   AI__Provider=AzureFoundry
   AzureFoundry__OpenAIEndpoint=https://<foundry-resource>.openai.azure.com/
   AzureFoundry__SearchEndpoint=https://<search-service>.search.windows.net
   Authentication__Mode=Entra
   Authentication__Entra__Authority=...
   Authentication__Entra__Audience=...
   OTEL_EXPORTER_OTLP_ENDPOINT=<collector, optional>
   ```
3. Deploy, for example with `dotnet publish src/Rag.Api -c Release` and your usual pipeline.

## Switching providers

Ollama and Azure OpenAI embedding models produce vectors of different sizes, so each provider has its own index. After changing `AI:Provider` (or the embedding model), run ingestion again for that provider.
