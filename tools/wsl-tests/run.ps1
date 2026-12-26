<#
.SYNOPSIS
	Runs the unit tests on Linux from Windows, through WSL, to find before a push what would fail in CI on Linux.

.DESCRIPTION
	1. Builds the solution in Release on Windows, or only the projects asked for.
	2. Runs the same test assemblies in WSL (run.sh), each on every framework it targets, several at a time.

	Tests that need a printer skip, as LATIPRIMERE_TEST_* variables aren't passed to WSL: for those, see
	tools/virtual-printers and tools/test-harness. It can't find what fails only on macOS.

	WSL needs the .NET 10 and .NET 11 runtimes, with ASP.NET Core, on its PATH or in ~/.dotnet. Each run's whole
	output is kept in out/wsl-tests. Exits with 1 if a test fails.

	Run it from anywhere; paths are relative to the repository.

.PARAMETER Project
	Test projects by name or part of it, matching case, such as AppSocket. None runs them all.

.PARAMETER NoBuild
	Runs the tests as last built in Release.

.PARAMETER Distribution
	The WSL distribution to use. The default is WSL's own default.

.EXAMPLE
	./tools/wsl-tests/run.ps1

.EXAMPLE
	./tools/wsl-tests/run.ps1 AppSocket Outbox
#>
param(
	[Parameter(Position = 0, ValueFromRemainingArguments = $true)]
	[string[]] $Project = @(),
	[switch] $NoBuild,
	[string] $Distribution
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path

if (-not (Get-Command wsl.exe -ErrorAction SilentlyContinue))
{
	throw 'WSL is not installed. See https://learn.microsoft.com/windows/wsl/install.'
}

if (-not $NoBuild)
{
	$targets = @(Join-Path $repository 'Latiprimere.slnx')

	if ($Project.Count -gt 0)
	{
		$targets = @(Get-ChildItem -Path (Join-Path $repository 'apps\*\*.Tests.csproj'), (Join-Path $repository 'samples\*\*.Tests.csproj'), (Join-Path $repository 'tests\*\*.Tests.csproj') |
			Where-Object { $name = $_.BaseName; @($Project | Where-Object { $name.Contains($_) }).Count -gt 0 } |
			ForEach-Object { $_.FullName })
	}

	foreach ($target in $targets)
	{
		Write-Host "== Building $(Split-Path -Leaf $target)"
		dotnet build $target --configuration Release --nologo --verbosity quiet
		if ($LASTEXITCODE -ne 0) { throw "Building $(Split-Path -Leaf $target) failed." }
	}
}

$wslArguments = @('--cd', $repository)
if ($Distribution)
{
	$wslArguments += @('--distribution', $Distribution)
}

Write-Host '== Running the tests in WSL'
wsl.exe @wslArguments --exec bash tools/wsl-tests/run.sh @Project
exit $LASTEXITCODE
