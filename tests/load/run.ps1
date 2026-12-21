param(
    [ValidateSet("read", "write", "mixed", "peak")]
    [string]$Scenario = "mixed",

    [ValidateRange(1, 180)]
    [int]$DurationSeconds = 120
)

$ErrorActionPreference = "Stop"

$root = Join-Path $PSScriptRoot "../.."

Push-Location $root

try {
    $compose = @(
        "--project-name", "dzen-comments-load",
        "-f", "docker-compose.yml",
        "-f", "docker-compose.loadtest.yml"
    )

    $rates = switch ($Scenario) {
        "read"  { @{ Read = 30; Write = 0 } }
        "write" { @{ Read = 0; Write = 15 } }
        "mixed" { @{ Read = 20; Write = 15 } }
        "peak"  { @{ Read = 30; Write = 30 } }
    }

    $runId = ([Guid]::NewGuid().ToString("N")).Substring(0, 24)

    $captchaCount = if ($rates.Write -gt 0) { $rates.Write * $DurationSeconds + 10 } else { 0 }

    if ($captchaCount -gt 0) {
        $sha256 = [System.Security.Cryptography.SHA256]::Create()

        try {
            $bytes = [System.Text.Encoding]::UTF8.GetBytes("ABC234")

            $hash = [BitConverter]::ToString(
                $sha256.ComputeHash($bytes)
            ).Replace("-", "")
        }
        finally {
            $sha256.Dispose()
        }

        $lua = Get-Content "tests/load/seed-captchas.lua" -Raw

        $scriptHash = (
            $lua |
                docker compose @compose exec -T redis redis-cli `
                    --raw -x SCRIPT LOAD
        ).Trim()

        if ($LASTEXITCODE -ne 0 -or $scriptHash -notmatch "^[a-f0-9]{40}$") {
            throw "Unable to load CAPTCHA seed script."
        }

        $saved = (
            docker compose @compose exec -T redis redis-cli `
                --raw EVALSHA $scriptHash 0 $runId $captchaCount $hash
        ).Trim()

        if ($LASTEXITCODE -ne 0 -or $saved -ne "$captchaCount") {
            throw "CAPTCHA seeding failed: $saved"
        }

        Write-Host "Prepared CAPTCHA challenges: $saved" `
            -ForegroundColor Green
    }

    $timestamp = Get-Date -Format "yyyyMMdd-HHmmss"

    $report = "tests/load/results/$Scenario-$timestamp.txt"

    New-Item -ItemType Directory -Force -Path "tests/load/results" |
        Out-Null

    Write-Host "Scenario: $Scenario"
    Write-Host "Duration: $DurationSeconds seconds"
    Write-Host "Read rate: $($rates.Read)/s"
    Write-Host "Write rate: $($rates.Write)/s"
    Write-Host "Run ID: $runId"

    docker compose @compose run --rm --no-deps `
        -e "READ_RATE=$($rates.Read)" `
        -e "WRITE_RATE=$($rates.Write)" `
        -e "DURATION_SECONDS=$DurationSeconds" `
        -e "CAPTCHA_RUN_ID=$runId" `
        k6 run --tag "test_run=$runId" /scripts/load.js |
        Tee-Object -FilePath $report

    if ($LASTEXITCODE -ne 0) {
        throw "Load test failed. See $report"
    }

    Write-Host "Load test passed. Report: $report" `
        -ForegroundColor Green
}
finally {
    Pop-Location
}
