# SCM-4359 — Equipment Rental Microservices

Software Configuration Management (Lectures 4, 5, and 6) practical assignment: a two-service distributed application supporting **REST**, **SOAP**, **gRPC**, and **WebSocket** interfaces on shared data, secured with **JWT**, containerized with **Docker**, and deployed to **Kubernetes (kind)** via an automated build/test/deploy pipeline.

## Assignment Configuration

| Setting | Value |
| --- | --- |
| **Student ID (last 4 digits)** | `4358` |
| **Assignment Number (N)** | `4359` |
| **Project** | Equipment Rental |
| **Service A** | `RentalTransactions` (REST, SOAP 1.1, WebSocket, JWT) |
| **Service B** | `RentalCredits` (gRPC capacity store) |
| **Kubernetes Namespace** | `scm-4359` |
| **Docker Images** | `scm-rental-transactions-4359:1.0.0`, `scm-rental-credits-4359:1.0.0` |
| **Business Rule** | `credits = quantity * days`; rental days must be between `1` and `4` (inclusive) |

### Initial Capacities

| Resource ID | Initial Capacity (Credits) |
| --- | --- |
| `4359-R1` | `4379` |
| `4359-R2` | `4384` |
| `4359-R3` | `4389` |

All configuration values are also stored in `assignment-config.json`.

## Dependency Versions

- **.NET SDK:** `10.0.400-preview.0.26322.102` (targeting `net10.0`)
- **RentalCredits (Service B):**
  - `Grpc.AspNetCore` `2.71.0`
  - `Microsoft.AspNetCore.OpenApi` `10.0.9`
- **RentalTransactions (Service A):**
  - `CoreWCF.Http` `1.9.2`
  - `CoreWCF.Primitives` `1.9.2`
  - `Grpc.AspNetCore` `2.71.0`
  - `Microsoft.AspNetCore.Authentication.JwtBearer` `10.*`
  - `Microsoft.AspNetCore.OpenApi` `10.0.9`
  - `Swashbuckle.AspNetCore.SwaggerUI` `11.0.1`
- **Container & Cluster Tools:** Docker Desktop, `kind`, `kubectl`

## Repository Structure

- `RentalCredits/` — Service B (gRPC capacity store + Dockerfile)
- `RentalTransactions/` — Service A (REST CRUD, SOAP availability, WebSocket notifications, JWT auth + Dockerfile)
- `RentalClient/` — .NET console WebSocket client
- `capacity.proto` — Shared proto3 contract
- `assignment-config.json` — Personalized assignment configuration
- `k8s/` — Kubernetes Namespace, Deployment, and Service manifests
- `soap-requests/` — Executable SOAP 1.1 XML requests (valid and invalid resource ID)
- `docs/` — Exported `openapi.json` and `availability.wsdl`
- `evidence/` — Captured test, pipeline, and rolling-update logs
- `new-token.ps1` — Local JWT generator script
- `test.ps1` — Automated end-to-end test suite
- `build-deploy.ps1` — Automated build, test, image load, and Kubernetes deployment pipeline

## Setup

1. Ensure **.NET 10 SDK**, **Docker Desktop**, **kind**, and **kubectl** are installed.
2. Create a local `kind` cluster named `scm` (if not already created):
   ```powershell
   kind create cluster --name scm