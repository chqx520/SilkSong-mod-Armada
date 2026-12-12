$source=Get-Content BeastflyPractice.cs -Raw
$test=(Get-Content SnapshotTest.cs -Raw)+$source.Substring($source.IndexOf('sealed class Snapshot'),$source.IndexOf('[BepInPlugin')-$source.IndexOf('sealed class Snapshot'))
$test|Set-Content SnapshotCombined.tmp.cs
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:SnapshotTest.exe SnapshotCombined.tmp.cs
if($LASTEXITCODE -ne 0){exit 1}
./SnapshotTest.exe
exit $LASTEXITCODE
