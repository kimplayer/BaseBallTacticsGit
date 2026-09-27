param(
    [string]$ToolName,
    [string]$ArgumentsJson = '{}',
    [string]$Resource,
    [string]$RequestFile,
    [string]$CodeFile
)
$ErrorActionPreference = 'Stop'
$mcpUrl = 'http://127.0.0.1:8080/mcp'
$headers = @{ Accept = 'application/json, text/event-stream'; 'Content-Type' = 'application/json' }
$initBody = @{ jsonrpc = '2.0'; id = 1; method = 'initialize'; params = @{ protocolVersion = '2024-11-05'; capabilities = @{}; clientInfo = @{ name = 'DugoutLocalVerification'; version = '1.0' } } } | ConvertTo-Json -Depth 20 -Compress
$init = Invoke-WebRequest -UseBasicParsing -Uri $mcpUrl -Method Post -Headers $headers -Body $initBody -TimeoutSec 30
if ($init.Headers['Mcp-Session-Id']) { $headers['Mcp-Session-Id'] = $init.Headers['Mcp-Session-Id'] }
$headers['MCP-Protocol-Version'] = '2024-11-05'
$notification = @{ jsonrpc = '2.0'; method = 'notifications/initialized' } | ConvertTo-Json -Compress
$null = Invoke-WebRequest -UseBasicParsing -Uri $mcpUrl -Method Post -Headers $headers -Body $notification -TimeoutSec 30
if ($CodeFile) {
    $sourceCode = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $CodeFile).Path)
    $request = @{ jsonrpc = '2.0'; id = 2; method = 'tools/call'; params = @{ name = 'execute_code'; arguments = @{ action = 'execute'; code = $sourceCode } } }
} elseif ($RequestFile) {
    $request = Get-Content -LiteralPath $RequestFile -Raw -Encoding UTF8 | ConvertFrom-Json
    $request | Add-Member -NotePropertyName jsonrpc -NotePropertyValue '2.0' -Force
    $request | Add-Member -NotePropertyName id -NotePropertyValue 2 -Force
} elseif ($Resource) {
    $request = @{ jsonrpc = '2.0'; id = 2; method = 'resources/read'; params = @{ uri = $Resource } }
} elseif ($ToolName) {
    $request = @{ jsonrpc = '2.0'; id = 2; method = 'tools/call'; params = @{ name = $ToolName; arguments = ($ArgumentsJson | ConvertFrom-Json) } }
} else { $request = @{ jsonrpc = '2.0'; id = 2; method = 'tools/list'; params = @{} } }
$payload = $request | ConvertTo-Json -Depth 80 -Compress
$result = Invoke-WebRequest -UseBasicParsing -Uri $mcpUrl -Method Post -Headers $headers -Body ([Text.Encoding]::UTF8.GetBytes($payload)) -TimeoutSec 240
if ($result.Content -match '(?m)^data: ') {
    foreach ($eventLine in ($result.Content -split "`n")) {
        if ($eventLine.StartsWith('data: ')) {
            $eventJson = $eventLine.Substring(6).Trim()
            $eventMessage = $eventJson | ConvertFrom-Json
            if ($eventMessage.id -eq 2) { $eventJson }
        }
    }
} else { $result.Content }
