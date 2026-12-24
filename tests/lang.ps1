# Compares the texts in src with the files in assets\lang: missing pairs, pairs nobody uses, lost {0} marks.
# Run it after changing a text or while adding a language.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$literal=[regex]'\G"((?:\\.|[^"\\])*)"'
$texts=New-Object 'System.Collections.Generic.HashSet[string]'
foreach($file in Get-ChildItem "$root\src\*.cs" | Where-Object { $_.Name -notlike '*Check*.cs' -and $_.Name -ne 'Lang.cs' }){
  $code=[IO.File]::ReadAllText($file.FullName)
  foreach($call in [regex]::Matches($code,'\b(?:Tr|Mark)\(')){
    # Every string of the first argument, because Tr(on?"Mute":"Unmute") holds two texts.
    $depth=0;$i=$call.Index+$call.Length
    while($i -lt $code.Length){
      $c=[string]$code[$i]
      if($c -eq '"'){
        $m=$literal.Match($code,$i);$i+=$m.Length
        if($code.Substring([Math]::Max(0,$m.Index-2),2) -notmatch '[=!]='){[void]$texts.Add([regex]::Unescape($m.Groups[1].Value))}
        continue
      }
      if('([{'.Contains($c)){$depth++}
      elseif(')]}'.Contains($c)){if($depth -eq 0){break};$depth--}
      elseif($c -eq ',' -and $depth -eq 0){break}
      $i++
    }
  }
}
function Marks($s){([regex]::Matches($s,'\{\d') | ForEach-Object Value | Sort-Object -Unique) -join ''}
$bad=0
foreach($file in Get-ChildItem "$root\assets\lang\*.json"){
  $pairs=New-Object 'System.Collections.Generic.Dictionary[string,string]'
  foreach($m in [regex]::Matches([IO.File]::ReadAllText($file.FullName),'(?m)^\s*"((?:\\.|[^"\\])*)"\s*:\s*"((?:\\.|[^"\\])*)"')){
    $pairs[[regex]::Unescape($m.Groups[1].Value)]=[regex]::Unescape($m.Groups[2].Value)
  }
  "$($file.Name): $($pairs.Count-1) pairs, $($texts.Count) texts in the code"
  # A forgotten comma or an extra quote would stop the whole program at the start.
  $json=[IO.File]::ReadAllText($file.FullName)
  try{
    if($PSVersionTable.PSVersion.Major -gt 5){[void][Text.Json.JsonDocument]::Parse($json)}
    else{Add-Type -AssemblyName System.Web.Extensions;[void](New-Object Web.Script.Serialization.JavaScriptSerializer).DeserializeObject($json)}
  }catch{"  not valid JSON: $(($_.Exception.InnerException.Message -split "`n")[0])";$bad++}
  if(!$pairs.ContainsKey('_name')){"  no `"_name`"";$bad++}
  foreach($t in $texts){
    if(!$pairs.ContainsKey($t) -or !$pairs[$t].Trim()){"  missing: $t";$bad++}
    elseif((Marks $t) -ne (Marks $pairs[$t])){"  the marks differ: $t";$bad++}
  }
  foreach($k in $pairs.Keys){if($k -ne '_name' -and !$texts.Contains($k)){"  not used: $k";$bad++}}
}
if($bad){"$bad to fix";exit 1}
'All languages are complete'
