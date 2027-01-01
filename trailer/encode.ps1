$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)
$ff = ".tools/filmencoder/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe"
$tracks = @("-hide_banner", "-v", "error", "-y", "-i", "logs/life-master.mp4",
    "-f", "s16le", "-ar", "44100", "-ac", "2", "-i", "logs/music.pcm", "-map", "0:v", "-map", "1:a")
& $ff @tracks -c:v copy -c:a aac -b:a 160k -movflags +faststart trailer/life.mp4
if ($LASTEXITCODE) { throw "Could not mux preview" }
& $ff @tracks -c:v libtheora -q:v 7 -pix_fmt yuv420p -c:a libvorbis -q:a 5 logs/life-final.ogv
if ($LASTEXITCODE) { throw "Could not encode film" }
foreach ($file in @("trailer/life.mp4","logs/life-final.ogv")) {
    $log = Join-Path logs ((Split-Path $file -Leaf) + ".check.log")
    & $ff -hide_banner -nostats -xerror -i $file -f null - *> $log
    Get-Content $log -Tail 2
    if ($LASTEXITCODE) { throw "Video decode failed" }
}
Copy-Item -LiteralPath logs/life-final.ogv -Destination Thrive/assets/videos/classroom-life.ogv -Force
