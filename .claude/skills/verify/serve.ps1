param([string]$Root, [int]$Port = 5300)
# Petit serveur de fichiers statiques pour tester la version publiée (comme un hébergeur).
$Root = (Resolve-Path $Root).Path
$types = @{
    '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript'; '.css' = 'text/css'
    '.json' = 'application/json'; '.wasm' = 'application/wasm'; '.png' = 'image/png'
    '.webmanifest' = 'application/manifest+json'; '.dat' = 'application/octet-stream'
    '.dll' = 'application/octet-stream'; '.pdb' = 'application/octet-stream'; '.ico' = 'image/x-icon'
}
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
Write-Host "Serving $Root on http://localhost:$Port/"
while ($listener.IsListening) {
    $ctx = $listener.GetContext()
    $path = [Uri]::UnescapeDataString($ctx.Request.Url.AbsolutePath.TrimStart('/'))
    $file = Join-Path $Root $path
    if ($path -eq '' -or -not (Test-Path $file -PathType Leaf)) { $file = Join-Path $Root 'index.html' }
    $ext = [IO.Path]::GetExtension($file).ToLowerInvariant()
    $ctx.Response.ContentType = if ($types.ContainsKey($ext)) { $types[$ext] } else { 'application/octet-stream' }
    $ctx.Response.Headers.Add('Cache-Control', 'no-cache')
    $bytes = [IO.File]::ReadAllBytes($file)
    $ctx.Response.ContentLength64 = $bytes.Length
    try { $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length) } catch {}
    $ctx.Response.Close()
}
