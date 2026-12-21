using UnrealBuildTool;

public class UE0EditorTarget : TargetRules
{
    public UE0EditorTarget(TargetInfo target) : base(target)
    {
        Type = TargetType.Editor;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("UE0");
    }
}
