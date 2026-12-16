param(
    [string]$Tag = "1.0.0",
    [string]$Namespace = "scm-4359",
    [string]$ClusterName = "scm",
    [string]$ImageA = "scm-rental-transactions-4359",
    [string]$ImageB = "scm-rental-credits-4359",
    [string]$DockerfileA = "RentalTransactions\Dockerfile",
    [string]$DockerfileB = "RentalCredits\Dockerfile",
    [string]$K8sDir = "k8s",
    [string]$SecretName = "jwt-secret",
    [string]$SecretKey = "JWT_SECRET",
    [string]$DeployA = "transactions",
    [string]$DeployB = "credits"
)

$ErrorActionPreference = "Stop"

function Invoke-Step {
    param(
        [string]$Name,
        [scriptblock]$Action
    )
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    $global:LASTEXITCODE = 0
    $prevPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        & $Action 2>&1 | Out-Host
    }
    finally {
        $ErrorActionPreference = $prevPref
    }
    if ($LASTEXITCODE -ne 0) {
        throw "Step failed ($LASTEXITCODE): $Name"
    }
}

New-Item -ItemType Directory -Force -Path "evidence" | Out-Null
$LogPath = "evidence\pipeline.log"
Start-Transcript -Path $LogPath -Force | Out-Null

try {
    Invoke-Step "Check Git Commit" {
        $commit = git rev-parse --short HEAD
        $branch = git rev-parse --abbrev-ref HEAD
        Write-Host "Branch: $branch | Commit: $commit"
    }

    Invoke-Step "Validate Runtime Secret" {
        if ([string]::IsNullOrWhiteSpace($env:JWT_SECRET)) {
            throw "Environment variable JWT_SECRET is not set. Set it before running this script."
        }
        Write-Host "JWT_SECRET is set."
    }

    Invoke-Step "Build Solution" {
        dotnet build --configuration Release
    }

    Invoke-Step "Run Tests" {
        if (Test-Path ".\test.ps1") {
            .\test.ps1
        } else {
            throw "test.ps1 not found in repo root."
        }
    }

    Invoke-Step "Docker Build Service B (${ImageB}:${Tag})" {
        docker build -t "${ImageB}:${Tag}" -f $DockerfileB .
    }

    Invoke-Step "Docker Build Service A (${ImageA}:${Tag})" {
        docker build -t "${ImageA}:${Tag}" -f $DockerfileA .
    }

    Invoke-Step "Load Images into kind ($ClusterName)" {
        kind load docker-image "${ImageB}:${Tag}" "${ImageA}:${Tag}" --name $ClusterName
    }

    Invoke-Step "Ensure Namespace ($Namespace)" {
        kubectl create namespace $Namespace --dry-run=client -o yaml | kubectl apply -f -
    }

    Invoke-Step "Create/Update Runtime Secret ($SecretName)" {
        kubectl create secret generic $SecretName `
            --from-literal="${SecretKey}=$env:JWT_SECRET" `
            -n $Namespace --dry-run=client -o yaml | kubectl apply -f -
    }

    Invoke-Step "Apply Kubernetes Manifests" {
        kubectl apply -f $K8sDir -n $Namespace
    }

    Invoke-Step "Wait for Service B Rollout" {
        kubectl rollout status "deployment/$DeployB" -n $Namespace --timeout=120s
    }

    Invoke-Step "Wait for Service A Rollout" {
        kubectl rollout status "deployment/$DeployA" -n $Namespace --timeout=120s
    }

    Invoke-Step "Verify Cluster Resources" {
        kubectl get pods,svc -n $Namespace
    }

    Write-Host "`nPipeline completed successfully." -ForegroundColor Green
}
catch {
    Write-Host "`nPIPELINE FAILED: $_" -ForegroundColor Red
    exit 1
}
finally {
    Stop-Transcript | Out-Null
}