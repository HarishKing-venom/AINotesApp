# AzureNotesAPI

AI-powered Notes API built on .NET 8 with Clean Architecture. Demonstrates end-to-end Azure integration: Azure AD authentication, Key Vault secret management, Blob Storage, Azure OpenAI, Azure AI Document Intelligence, Application Insights, and event-driven processing via Azure Functions.

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                              Clients / Swagger UI                           │
└───────────────────────────────────┬─────────────────────────────────────────┘
                                    │ HTTPS + Bearer JWT
                                    ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                          AzureNotesAPI  (App Service)                       │
│                                                                             │
│  ┌──────────────┐   ┌──────────────────┐   ┌──────────────────────────┐    │
│  │  Controllers │──▶│ Application      │──▶│ Infrastructure           │    │
│  │  (API layer) │   │ Services         │   │ Repositories / Azure SDK │    │
│  └──────────────┘   │ NoteService      │   │ BlobStorageService       │    │
│                     │ AttachmentService│   │ OpenAIService            │    │
│                     │ AdminService     │   │ AISummarizationQueue     │    │
│                     └──────────────────┘   │ DocumentExtractionSvc    │    │
│                                            └──────────────┬───────────┘    │
└────────────────────────────────────────────────────────────┼───────────────┘
                                                             │
          ┌──────────────────────────────────────────────────┼──────────────┐
          │                                                  │              │
          ▼                                                  ▼              ▼
┌──────────────────┐   ┌──────────────────┐   ┌─────────────────┐  ┌──────────────────┐
│  Azure Entra ID  │   │  Azure Key Vault │   │  Azure SQL DB   │  │  Azure Blob      │
│  (JWT validation │   │  (all secrets)   │   │  (EF Core)      │  │  Storage         │
│   + App Roles)   │   │                  │   │                 │  │  note-attachments│
└──────────────────┘   └──────────────────┘   └─────────────────┘  └──────────────────┘
                                                                             │
                                                                             ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                     AzureNotesFunc  (Function App — Consumption)            │
│                                                                             │
│  ┌──────────────────────────┐  ┌──────────────────────────────────────┐    │
│  │ ProcessNoteAttachment    │  │ ProcessAISummarizationQueue          │    │
│  │ BlobTrigger              │  │ QueueTrigger: ai-summarization-queue │    │
│  │ → DocumentIntelligence   │  │ → OpenAI summarize + tag             │    │
│  │ → OpenAI summarize       │  │ → persist to SQL                     │    │
│  └──────────────────────────┘  └──────────────────────────────────────┘    │
│  ┌──────────────────────────┐  ┌──────────────────────────────────────┐    │
│  │ PurgeDeletedNotes        │  │ GenerateNoteEmbeddings               │    │
│  │ TimerTrigger: 2 AM UTC   │  │ HttpTrigger POST /api/embeddings/{id}│    │
│  │ → delete blobs + SQL rows│  │ → OpenAI text-embedding-3-small      │    │
│  └──────────────────────────┘  └──────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────────────────────┘
          │                              │
          ▼                              ▼
┌──────────────────────┐    ┌────────────────────────────┐
│  Azure OpenAI        │    │  Azure AI Document         │
│  gpt-4o (chat)       │    │  Intelligence              │
│  text-embedding-3-   │    │  prebuilt-read model       │
│  small (embeddings)  │    │  (PDF, image, text OCR)    │
└──────────────────────┘    └────────────────────────────┘
          │
          ▼
┌──────────────────────┐    ┌────────────────────────────┐
│  Azure Storage Queue │    │  Application Insights      │
│  ai-summarization-   │    │  (telemetry, custom events │
│  queue               │    │   metrics, exceptions)     │
└──────────────────────┘    └────────────────────────────┘
```

---

## Azure Resource Provisioning Checklist

### 1. Resource Group
```bash
az group create --name rg-azurenotes --location eastus
```

### 2. Azure Entra ID App Registration
```bash
# Create the app registration
az ad app create --display-name "AzureNotesAPI" \
  --identifier-uris "api://AzureNotesAPI"

# Note the appId (ClientId) and tenantId from the output

# Add App Roles (do this in the Azure Portal under App Registration → App Roles)
# Role 1: Notes.Admin  (allowedMemberTypes: User)
# Role 2: Notes.Write  (allowedMemberTypes: User)
# Role 3: Notes.Read   (allowedMemberTypes: User)

# Expose an API scope: Notes.Read
# URI: api://{clientId}/Notes.Read
```

### 3. Azure Key Vault
```bash
az keyvault create --name kv-azurenotes --resource-group rg-azurenotes --location eastus

# Store secrets (use double-dash separator for nested config keys)
az keyvault secret set --vault-name kv-azurenotes --name "AzureAd--TenantId"            --value "<your-tenant-id>"
az keyvault secret set --vault-name kv-azurenotes --name "AzureAd--ClientId"            --value "<your-client-id>"
az keyvault secret set --vault-name kv-azurenotes --name "ConnectionStrings--SqlDatabase" --value "<your-sql-connection-string>"
az keyvault secret set --vault-name kv-azurenotes --name "AzureStorage--AccountName"    --value "<your-storage-account-name>"
az keyvault secret set --vault-name kv-azurenotes --name "AzureOpenAI--Endpoint"        --value "https://<your-openai-resource>.openai.azure.com/"
az keyvault secret set --vault-name kv-azurenotes --name "AzureOpenAI--ApiKey"          --value "<your-openai-key>"
az keyvault secret set --vault-name kv-azurenotes --name "ApplicationInsights--ConnectionString" --value "<your-appinsights-connection-string>"
az keyvault secret set --vault-name kv-azurenotes --name "DocumentIntelligence--Endpoint" --value "https://<your-di-resource>.cognitiveservices.azure.com/"
```

### 4. Azure SQL Database
```bash
az sql server create --name sql-azurenotes --resource-group rg-azurenotes \
  --location eastus --admin-user sqladmin --admin-password "<password>"

az sql db create --resource-group rg-azurenotes --server sql-azurenotes \
  --name AzureNotesDB --service-objective S1
```

### 5. Azure Storage Account
```bash
az storage account create --name stazurenotes --resource-group rg-azurenotes \
  --location eastus --sku Standard_LRS

# Create the blob container and queue
az storage container create --name note-attachments --account-name stazurenotes
az storage queue create --name ai-summarization-queue --account-name stazurenotes
```

### 6. Azure OpenAI
```bash
az cognitiveservices account create --name oai-azurenotes --resource-group rg-azurenotes \
  --kind OpenAI --sku S0 --location eastus

# Deploy models in the Azure Portal or via CLI:
# - gpt-4o          (deployment name: gpt-4o)
# - text-embedding-3-small (deployment name: text-embedding-3-small)
```

### 7. Azure AI Document Intelligence
```bash
az cognitiveservices account create --name di-azurenotes --resource-group rg-azurenotes \
  --kind FormRecognizer --sku S0 --location eastus
```

### 8. Application Insights
```bash
az monitor app-insights component create --app ai-azurenotes \
  --resource-group rg-azurenotes --location eastus
```

### 9. App Service (API)
```bash
az appservice plan create --name asp-azurenotes --resource-group rg-azurenotes \
  --sku B2 --is-linux

az webapp create --name app-azurenotes --resource-group rg-azurenotes \
  --plan asp-azurenotes --runtime "DOTNETCORE:8.0"

# Enable system-assigned Managed Identity
az webapp identity assign --name app-azurenotes --resource-group rg-azurenotes

# Set KeyVaultName app setting
az webapp config appsettings set --name app-azurenotes --resource-group rg-azurenotes \
  --settings KeyVaultName=kv-azurenotes
```

### 10. Function App
```bash
az functionapp create --name func-azurenotes --resource-group rg-azurenotes \
  --storage-account stazurenotes --consumption-plan-location eastus \
  --runtime dotnet-isolated --runtime-version 8 --functions-version 4

# Enable system-assigned Managed Identity
az functionapp identity assign --name func-azurenotes --resource-group rg-azurenotes

# Set KeyVaultName app setting
az functionapp config appsettings set --name func-azurenotes --resource-group rg-azurenotes \
  --settings KeyVaultName=kv-azurenotes
```

### 11. RBAC Role Assignments

Grant the Managed Identities of both the App Service and Function App the following roles:

```bash
# Get the principal IDs
API_PRINCIPAL=$(az webapp identity show --name app-azurenotes --resource-group rg-azurenotes --query principalId -o tsv)
FUNC_PRINCIPAL=$(az functionapp identity show --name func-azurenotes --resource-group rg-azurenotes --query principalId -o tsv)
STORAGE_ID=$(az storage account show --name stazurenotes --resource-group rg-azurenotes --query id -o tsv)
OPENAI_ID=$(az cognitiveservices account show --name oai-azurenotes --resource-group rg-azurenotes --query id -o tsv)
DI_ID=$(az cognitiveservices account show --name di-azurenotes --resource-group rg-azurenotes --query id -o tsv)
KV_ID=$(az keyvault show --name kv-azurenotes --resource-group rg-azurenotes --query id -o tsv)

for PRINCIPAL in $API_PRINCIPAL $FUNC_PRINCIPAL; do
  # Key Vault Secrets User
  az role assignment create --assignee $PRINCIPAL --role "Key Vault Secrets User" --scope $KV_ID

  # Storage Blob Data Contributor (needed for user-delegation SAS + blob read/write)
  az role assignment create --assignee $PRINCIPAL --role "Storage Blob Data Contributor" --scope $STORAGE_ID

  # Storage Queue Data Contributor
  az role assignment create --assignee $PRINCIPAL --role "Storage Queue Data Contributor" --scope $STORAGE_ID

  # Cognitive Services OpenAI User
  az role assignment create --assignee $PRINCIPAL --role "Cognitive Services OpenAI User" --scope $OPENAI_ID

  # Cognitive Services User (Document Intelligence)
  az role assignment create --assignee $PRINCIPAL --role "Cognitive Services User" --scope $DI_ID
done
```

### 12. Assign App Roles to Users

1. In the Azure Portal, navigate to **Azure Active Directory → Enterprise Applications**.
2. Find **AzureNotesAPI**.
3. Go to **Users and groups → Add user/group**.
4. Select the user and assign the desired role (`Notes.Admin`, `Notes.Write`, or `Notes.Read`).

---

## Local Development

### Prerequisites
- .NET 8 SDK
- Azure CLI (`az`)
- SQL Server or Azure SQL (or set `AZURE_NOTES_CONNSTR` for migrations)

### Setup

1. **Log in to Azure CLI** — `DefaultAzureCredential` picks up your identity automatically:
   ```bash
   az login
   az account set --subscription "<your-subscription-id>"
   ```

2. **Set `KeyVaultName`** in `src/AzureNotesAPI.API/appsettings.Development.json`:
   ```json
   {
     "KeyVaultName": "kv-azurenotes"
   }
   ```
   All secrets are then loaded from Key Vault at startup using your CLI identity.

3. **Run the API**:
   ```bash
   cd src/AzureNotesAPI.API
   dotnet run
   ```
   Swagger UI is available at `https://localhost:5001/swagger`.

4. **Run the Function App locally**:
   ```bash
   cd functions/AzureNotesFunc
   # Install Azure Functions Core Tools if needed: npm i -g azure-functions-core-tools@4
   func start
   ```
   Update `local.settings.json` with your Key Vault name and storage account name.

---

## EF Core Migrations

```bash
# Apply all migrations to the target database
dotnet ef database update \
  --project src/AzureNotesAPI.Infrastructure \
  --startup-project src/AzureNotesAPI.API \
  --context NotesDbContext

# Add a new migration
dotnet ef migrations add <MigrationName> \
  --project src/AzureNotesAPI.Infrastructure \
  --startup-project src/AzureNotesAPI.API \
  --output-dir Data/Migrations \
  --context NotesDbContext

# Override the design-time connection string without editing code
AZURE_NOTES_CONNSTR="Server=...;Database=AzureNotesDB;..." dotnet ef migrations add <Name> ...
```

---

## Running Tests

```bash
dotnet test tests/AzureNotesAPI.Tests
```

---

## Deployment

### API — Azure App Service

```bash
cd src/AzureNotesAPI.API
dotnet publish -c Release -o ./publish

az webapp deploy --name app-azurenotes --resource-group rg-azurenotes \
  --src-path ./publish --type zip
```

### Function App — Consumption Plan

```bash
cd functions/AzureNotesFunc
dotnet publish -c Release -o ./publish

# Zip and deploy
cd publish && zip -r ../func.zip . && cd ..
az functionapp deployment source config-zip \
  --name func-azurenotes --resource-group rg-azurenotes --src func.zip
```

---

## HTTP Requests (VS Code REST Client)

Save as `requests.http` and open with the [REST Client](https://marketplace.visualstudio.com/items?itemName=humao.rest-client) extension.

```http
### Variables
@baseUrl = https://localhost:5001
@token = Bearer <paste-your-jwt-here>
@noteId = 00000000-0000-0000-0000-000000000000
@attachmentId = 00000000-0000-0000-0000-000000000000

### ── Notes ──────────────────────────────────────────────────────────────────

### List notes (paginated)
GET {{baseUrl}}/api/notes?page=1&pageSize=20
Authorization: {{token}}

###

### Get a single note
GET {{baseUrl}}/api/notes/{{noteId}}
Authorization: {{token}}

###

### Create a note
POST {{baseUrl}}/api/notes
Authorization: {{token}}
Content-Type: application/json

{
  "title": "My First Note",
  "content": "This is the content of my first note. It can be up to 50,000 characters."
}

###

### Update a note
PUT {{baseUrl}}/api/notes/{{noteId}}
Authorization: {{token}}
Content-Type: application/json

{
  "title": "Updated Title",
  "content": "Updated content for the note."
}

###

### Soft-delete a note
DELETE {{baseUrl}}/api/notes/{{noteId}}
Authorization: {{token}}

###

### Summarize a note synchronously
POST {{baseUrl}}/api/notes/{{noteId}}/summarize
Authorization: {{token}}

###

### Summarize a note asynchronously (enqueue)
POST {{baseUrl}}/api/notes/{{noteId}}/summarize?async=true
Authorization: {{token}}

###

### Ask a question about a note
POST {{baseUrl}}/api/notes/{{noteId}}/ask
Authorization: {{token}}
Content-Type: application/json

{
  "question": "What are the main topics covered in this note?"
}

###

### Get AI-generated tags for a note
GET {{baseUrl}}/api/notes/{{noteId}}/tags
Authorization: {{token}}

###

### ── Attachments ─────────────────────────────────────────────────────────────

### List attachments for a note
GET {{baseUrl}}/api/notes/{{noteId}}/attachments
Authorization: {{token}}

###

### Upload an attachment (multipart/form-data)
POST {{baseUrl}}/api/notes/{{noteId}}/attachments
Authorization: {{token}}
Content-Type: multipart/form-data; boundary=----Boundary

------Boundary
Content-Disposition: form-data; name="file"; filename="document.pdf"
Content-Type: application/pdf

< ./document.pdf
------Boundary--

###

### Get a SAS download URL for an attachment
GET {{baseUrl}}/api/notes/{{noteId}}/attachments/{{attachmentId}}/download
Authorization: {{token}}

###

### Delete an attachment
DELETE {{baseUrl}}/api/notes/{{noteId}}/attachments/{{attachmentId}}
Authorization: {{token}}

###

### ── Admin ───────────────────────────────────────────────────────────────────

### List all notes (admin only)
GET {{baseUrl}}/api/admin/notes?page=1&pageSize=20
Authorization: {{token}}

###

### Get stats (admin only)
GET {{baseUrl}}/api/admin/stats
Authorization: {{token}}

###

### ── Health ──────────────────────────────────────────────────────────────────

### Health check
GET {{baseUrl}}/health

###

### ── Function App ────────────────────────────────────────────────────────────

### Generate embeddings for a note (requires function key)
POST https://func-azurenotes.azurewebsites.net/api/embeddings/{{noteId}}
x-functions-key: <your-function-key>
```
