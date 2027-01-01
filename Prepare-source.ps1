$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (Test-Path Thrive) {throw 'Thrive already exists. Use a new folder.'}
git lfs version
if ($LASTEXITCODE) {throw 'Install Git LFS first.'}
git clone --branch v2.0.0 --depth 1 https://github.com/Revolutionary-Games/Thrive.git Thrive
if ($LASTEXITCODE) {throw 'Could not clone Thrive.'}
if ((git -C Thrive rev-parse HEAD) -ne '4595d2a18502f738761c55afd63233531030b8ca') {throw 'Unexpected upstream revision.'}
git -C Thrive submodule update --init --recursive
if ($LASTEXITCODE) {throw 'Submodule checkout failed.'}
git -C Thrive lfs pull
if ($LASTEXITCODE) {throw 'Asset download failed.'}
Copy-Item -Path 'classroom\*' -Destination Thrive -Recurse -Force
Write-Host 'Game source prepared. Follow BUILD.md for compilation.'
