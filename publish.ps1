# Builds a single LifeOrganiser.exe into .\publish (no .NET install needed to run it).
# Run from this folder:  .\publish.ps1
dotnet publish src/LifeOrganiser/LifeOrganiser.csproj -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o publish
Write-Host "Done: publish\LifeOrganiser.exe"
