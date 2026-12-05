param([string]$PackageSource)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$verificationRoot = Join-Path $projectRoot '../Temp/CombatVerification'
$testProjectDirectory = Join-Path $verificationRoot 'tests'
New-Item -ItemType Directory -Force -Path $testProjectDirectory | Out-Null
$hotfixProject = Join-Path $projectRoot 'Server/Hotfix/Hotfix.csproj'
$programSource = Join-Path $PSScriptRoot 'Program.cs'
$configSource = Join-Path $projectRoot 'LuBanTools/DataTables/output'
$testProject = Join-Path $testProjectDirectory 'CombatRegression.csproj'
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net8.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$hotfixProject" />
    <Compile Include="$programSource" Link="Program.cs" />
    <None Include="$configSource/enemy_wave.json" Link="Config/enemy_wave.json" CopyToOutputDirectory="PreserveNewest" />
    <None Include="$configSource/enemy_wave_spawn_option.json" Link="Config/enemy_wave_spawn_option.json" CopyToOutputDirectory="PreserveNewest" />
    <None Include="$configSource/match_rule.json" Link="Config/match_rule.json" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath $testProject -Encoding utf8

$artifactsDirectory = Join-Path $verificationRoot 'server'
$restoreArguments = @()
if ($PackageSource) { $restoreArguments = @('--source', $PackageSource) }
dotnet build $testProject --artifacts-path $artifactsDirectory --ignore-failed-sources -p:NuGetAudit=false --nologo -v minimal @restoreArguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
dotnet (Join-Path $artifactsDirectory 'bin/CombatRegression/debug/CombatRegression.dll')
exit $LASTEXITCODE
