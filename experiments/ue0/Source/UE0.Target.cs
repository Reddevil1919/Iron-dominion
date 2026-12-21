using UnrealBuildTool;

public class UE0Target : TargetRules
{
    public UE0Target(TargetInfo target) : base(target)
    {
        Type = TargetType.Game;
        DefaultBuildSettings = BuildSettingsVersion.V5;
        ExtraModuleNames.Add("UE0");
    }
}
