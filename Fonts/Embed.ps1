param([string]$Target)
$writer = [System.Resources.ResourceWriter]::new($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Target))
try {
 foreach ($name in 'Poppins-Regular.ttf','Poppins-SemiBold.ttf','OFL.txt') {
  $stream = [IO.File]::OpenRead((Join-Path $PSScriptRoot $name))
  $writer.AddResource("fonts/"+$name.ToLowerInvariant(),$stream,$true)
 }
} finally { $writer.Dispose() }
