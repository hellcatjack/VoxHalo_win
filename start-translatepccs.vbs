Set fso = CreateObject("Scripting.FileSystemObject")
Set shell = CreateObject("WScript.Shell")

root = fso.GetParentFolderName(WScript.ScriptFullName)
portableExe = root & "\dist\TranslatePccs-win-x64-portable\TranslatePccs.App.exe"
debugExe = root & "\src\TranslatePccs.App\bin\Debug\net8.0-windows\TranslatePccs.App.exe"

If fso.FileExists(portableExe) Then
    shell.Run """" & portableExe & """", 1, False
ElseIf fso.FileExists(debugExe) Then
    shell.Run """" & debugExe & """", 1, False
Else
    MsgBox "TranslatePCCS executable was not found. Run publish-portable.bat or build the solution first.", 48, "TranslatePCCS"
End If
