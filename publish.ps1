param(
    [ValidateSet('Aot', 'TrimmedReadyToRun')]
    [string] $Mode = 'Aot',

    [string] $Runtime = 'win-x64',

    [string] $Configuration = 'Release',

    [string] $OutputRoot = (Join-Path $PSScriptRoot 'artifacts/publish')
)

$ErrorActionPreference = 'Stop'

$projects = @(
    'src/Reach.Local.Cli/Reach.Local.Cli.csproj',
    'src/Reach.Local.Server/Reach.Local.Server.csproj',
    'src/Reach.Remote.Agent/Reach.Remote.Agent.csproj'
)

$publishProperties = switch ($Mode) {
    'Aot' {
        @(
            '-p:PublishAot=true'
        )
    }
    'TrimmedReadyToRun' {
        @(
            '-p:PublishAot=false',
            '-p:PublishTrimmed=true',
            '-p:PublishReadyToRun=true'
        )
    }
}

foreach ($project in $projects) {
    $projectName = [System.IO.Path]::GetFileNameWithoutExtension($project)
    $outputPath = Join-Path $OutputRoot (Join-Path $Mode (Join-Path $Runtime $projectName))

    dotnet publish $project `
        --configuration $Configuration `
        --runtime $Runtime `
        --self-contained true `
        --output $outputPath `
        @publishProperties
}
