param([string]$GameDir = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\Hollow Knight Silksong'))
$ErrorActionPreference='Stop'
$g=$GameDir
$b="$g\BepInEx\core"
$d="$g\Hollow Knight Silksong_Data\Managed"
$refs=@("$b\BepInEx.dll","$b\0Harmony.dll")
foreach($name in 'Assembly-CSharp','UnityEngine','UnityEngine.UI','UnityEngine.UIModule','UnityEngine.AnimationModule','Unity.TextMeshPro','UnityEngine.CoreModule','UnityEngine.IMGUIModule','UnityEngine.InputLegacyModule','UnityEngine.Physics2DModule','UnityEngine.TextRenderingModule','netstandard','Unity.ResourceManager','PlayMaker','TeamCherry.SharedUtils'){
 $refs+="$d\$name.dll"
}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /optimize+ /out:BeastflyPractice.dll ($refs | ForEach-Object {"/reference:$_"}) BeastflyPractice.cs ArmadaOptions.cs
exit $LASTEXITCODE
