param(
  [Parameter(Mandatory = $true, Position = 0)][string]$Command,
  [int]$Port = 7391,
  [int]$TimeoutSec = 120,
  [switch]$Json,
  [switch]$Stream
)

# 通过本地 TCP 通道给游戏里的 AgentBridge 插件发命令，拿回完整输出。
#
# 文本模式：.\tools\bridge.ps1 "shot a; state"    （分号会被换成换行）
# JSON 模式：.\tools\bridge.ps1 -Json '{"commands":[{"cmd":"state"}]}'
#            .\tools\bridge.ps1 -Json req.json      （参数是文件路径时读文件）
# 流式模式：.\tools\bridge.ps1 -Stream '{"stream":true,"commands":[...]}'  逐行打印事件
# 协议见 docs\bridge-protocol.md。

$client = New-Object System.Net.Sockets.TcpClient
try {
  $client.Connect('127.0.0.1', $Port)
} catch {
  Write-Output "connect failed: $($_.Exception.Message)"
  exit 1
}

if ($Json -or $Stream) {
  $body = if (Test-Path -LiteralPath $Command) { Get-Content -LiteralPath $Command -Raw } else { $Command }
} else {
  $body = $Command.Replace(';', "`n")
}

$netStream = $client.GetStream()
$payload = $body.TrimEnd() + "`n<<<END>>>"
$bytes = [Text.Encoding]::UTF8.GetBytes($payload)
$netStream.Write($bytes, 0, $bytes.Length)
$netStream.Flush()

$client.ReceiveTimeout = $TimeoutSec * 1000

if ($Stream) {
  # 事件流：一行一个事件，收到 end 就收工（服务端那边也会因为连接关闭中止剩余命令）
  $reader = New-Object IO.StreamReader($netStream, [Text.Encoding]::UTF8)
  while ($true) {
    $line = $reader.ReadLine()
    if ($null -eq $line) { break }
    Write-Output $line
    if ($line -match '^\{"ev":"end"') { break }
  }
  $client.Close()
  return
}

$buf = New-Object byte[] 8192
$sb = New-Object System.Text.StringBuilder
while ($true) {
  try {
    $n = $netStream.Read($buf, 0, $buf.Length)
  } catch {
    [void]$sb.Append("`nread failed: $($_.Exception.Message)")
    break
  }
  if ($n -le 0) { break }
  [void]$sb.Append([Text.Encoding]::UTF8.GetString($buf, 0, $n))
}

$client.Close()
$sb.ToString()

