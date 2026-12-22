$ErrorActionPreference = "Stop"

$container = "dzen-comments-demo-frontend-1"

$raw = docker inspect $container

if ($LASTEXITCODE -ne 0) {
    throw "Demo frontend container not found."
}

$info = ($raw | Out-String | ConvertFrom-Json)[0]

$bindings = @($info.HostConfig.PortBindings.'80/tcp')

if ($bindings.Count -ne 1 -or
    $bindings[0].HostIp -ne "127.0.0.1" -or
    $bindings[0].HostPort -ne "8080") {
    throw "Demo frontend must be published on 127.0.0.1:8080 only."
}

if ($info.Config.Labels.'com.docker.compose.project' -ne "dzen-comments-demo") {
    throw "Unexpected Docker Compose project."
}

$networks = @($info.NetworkSettings.Networks.PSObject.Properties)

if ($networks.Count -ne 1 -or
    $networks[0].Name -ne "dzen-comments-demo_proxy-network") {
    throw "Unexpected frontend network configuration."
}

$gateway = $networks[0].Value.Gateway

$address = [System.Net.IPAddress]::Parse($gateway)

if ($address.AddressFamily -ne
    [System.Net.Sockets.AddressFamily]::InterNetwork) {
    throw "An IPv4 Docker gateway is required."
}

$configuration = @"
# Temporary Cloudflare Tunnel demo configuration.
set_real_ip_from $gateway;
real_ip_header CF-Connecting-IP;
real_ip_recursive off;
"@

$configuration | docker exec -i $container sh -c '
    set -e

    file=/etc/nginx/conf.d/00-demo-real-ip.conf

    if [ -f "$file" ]; then
        cp "$file" "$file.bak"
    fi

    cat > "$file"

    if nginx -t && nginx -s reload; then
        rm -f "$file.bak"
    else
        if [ -f "$file.bak" ]; then
            mv "$file.bak" "$file"
        else
            rm -f "$file"
        fi

        exit 1
    fi
'

if ($LASTEXITCODE -ne 0) {
    throw "Failed to configure Nginx."
}

Write-Host "Trusted Docker gateway: $gateway"
Write-Host "Demo real IP configuration enabled." -ForegroundColor Green
