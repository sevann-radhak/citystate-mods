using Xunit;

namespace CityChallenges.ContractTests
{
    /// <summary>The game members of the monuments (the placed objects, the tool and the window), checked against the installed game.</summary>
    public partial class ContractTests
    {
        [Fact]
        public void Monuments_the_props_and_the_library_have_the_members_used()
        {
            WithGame("Monuments: props", check =>
            {
                NeedMembers("props", "SGModManager", "AddProp", "ResolveProp");
                NeedMembers("props", "SGModScene", "playerProps");
                NeedMembers("props", "PropDefinition", "prefab", "propSize", "playerBuildable", "parkKind", "seats", "propTypes");
                NeedMembers("props", "Seat", "position", "yaw");
                NeedMembers("props", "PropsLibrary", "playerProps");
                NeedMembers("props", "Assets", "Props0");
                NeedMembers("props", "PropData", "contentID", "position", "rotation");
                NeedMembers("props", "PropEntry", "go", "data");
                NeedMembers("props", "DataManager", "allProps");
            });
        }

        [Fact]
        public void Monuments_the_edit_functions_are_there()
        {
            WithGame("Monuments: edit", check =>
            {
                NeedMembers("edit", "SGModEdit", "TryAddProp", "TryMoveProp", "TryRemoveProp", "GroundHeight");
                NeedMembers("water", "TerrainMaskMap", "_", "UnderWater");
                NeedMembers("show", "Raycaster", "_", "buildingsOnly");
            });
        }

        [Fact]
        public void Monuments_the_input_sun_and_flames_members_are_there()
        {
            WithGame("Monuments: input, sun and flames", check =>
            {
                NeedMembers("input", "SGInput", "GetAction", "GetActionDown", "GetSecondaryClick");
                NeedMembers("input", "PlayerInputAction", "Modifier", "PrimaryAction");
                NeedMembers("input", "ToolManager", "UsedHint", "confirmationPanel");
                NeedMembers("sun", "Sun", "hour", "maxHour");
                NeedMembers("flames", "Smoke", "_", "material", "windSpeed", "cycleSeconds", "lodDistance",
                    "OutletsId", "PlumesId", "TimeId", "WindId", "CycleId");
                NeedMembers("flames", "VPIGFloraManager", "windDirection");
                NeedMembers("flames", "Metropolis_Camera", "cam");
                NeedMembers("flames", "TrafficManager", "agentTypes");
                NeedMembers("trees", "FloraMatrix", "_", "ClearFloraAtWorldPosition");
                NeedMembers("money", "SG", "HALFWORLD", "MetroDollar");
            });
        }

        [Fact]
        public void Monuments_the_tool_members_are_there()
        {
            WithGame("Monuments: tool", check =>
            {
                NeedMembers("tool", "PropTool", "PropOverlapsBlocker", "PlacementBounds", "constructionCostToolTip");
                NeedMembers("tool", "MoneyToolTip", "ShowMessage", "Hide");
                NeedMembers("tool", "SGModAPI", "OpenTool", "CloseTool", "Notify");
                NeedMembers("tool", "ToolManager", "RequestDataConfirmation", "CancelConfirmation", "confirmationPanel", "Hint", "propTool");
                NeedMembers("tool", "Raycaster", "hit", "overUI");
                NeedMembers("tool", "Metropolis_Camera", "RestoreSavedState", "scrollwheelSensity", "DesiredRotation");
                NeedMembers("tool", "MainInterface", "propsUIRectTransform");
                NeedMembers("tool", "TrafficManager", "agentTypes");
                NeedMembers("tool", "SFX", "PlayUI");
            });
        }

        [Fact]
        public void Look_inside_the_members_are_there()
        {
            WithGame("Look inside", check =>
            {
                NeedMembers("inside", "Metropolis_Camera", "_", "LookAt", "follower", "followingAgent", "RestoreSavedState");
                NeedMembers("inside", "MainInterface", "_", "showAlertIcons", "alertsChanged", "uiCanvas", "alertCanvas");
                NeedMembers("inside", "SGInput", "_", "GetAction");
                NeedMembers("inside", "Sun", "_", "hour", "maxHour");
                NeedMembers("inside", "PlayerInputAction", "MoveCameraLeft", "MoveCameraRight", "MoveCameraForward", "MoveCameraBackward", "SecondaryAction");
            });
        }
    }
}
