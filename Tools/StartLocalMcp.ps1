$ErrorActionPreference = 'Stop'
$serverExe = 'C:\Users\00tjs\AppData\Local\uv\cache\archive-v0\NzY1ZOiMNPQtxN9x\Scripts\mcp-for-unity.exe'
if (-not (Test-Path -LiteralPath $serverExe)) { throw 'The cached Unity MCP server is unavailable.' }
if (Get-NetTCPConnection -LocalPort 8080 -State Listen -ErrorAction SilentlyContinue) { 'Local MCP listener already exists.'; return }
$projectPath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$serverProcess = Start-Process -FilePath $serverExe -ArgumentList @('--transport', 'http', '--http-url', 'http://127.0.0.1:8080') -WorkingDirectory $projectPath -WindowStyle Hidden -RedirectStandardOutput (Join-Path $projectPath 'Logs/canvas-mcp-out.log') -RedirectStandardError (Join-Path $projectPath 'Logs/canvas-mcp-error.log') -PassThru
[pscustomobject]@{ Started = $serverProcess.Id; LocalOnly = 'http://127.0.0.1:8080' } | ConvertTo-Json
