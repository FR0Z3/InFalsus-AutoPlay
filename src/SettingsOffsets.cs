namespace InFalsusAutoPlay;

internal static class SettingsOffsets
{
	internal static int Panel_AssistMode = 128;
	/// <summary>A plain row used as the clone template (the game keeps it for the
	/// "damage numbers" setting, which is a two-state bar like the one we add).</summary>
	internal static int Panel_DamageNumbers = 88;

	/// <summary>Constrained2D.Id, used only to describe a layout element in the log.</summary>
	internal static int C2d_Id = 376;

	internal static int Panel_TooltipTarget = 192;

	internal static int Bar_Self = 32;

	internal static int Bar_Buttons = 40;

	internal static int Bar_DisabledElements = 56;

	internal static int Bar_ActiveElements = 64;

	internal static int Bar_TitleTexts = 88;

	internal static int Bar_OnValueChanged = 104;

	internal static int Bar_Index = 112;

	internal static int Bar_Value = 116;

	internal const long Rva_Bar_SelectIndex = 7152784L;

	internal const long Rva_Bar_SetValue = 7151728L;

	internal static int FastText_TextParameters = 56;

	internal static int TextParameters_Size = 80;

	internal const long Rva_FastText_SetNonLocalized = 4385104L;

	internal const long Rva_FastText_SetTextParameters = 4385712L;

	internal const long Rva_TooltipOwnerClass = 51969960L;

	internal const int Class_Statics = 184;

	internal static int Singleton_Tooltip = 72;

	internal static void Resolve()
	{
		Panel_AssistMode = FieldResolver.Field("UiSettingGameplayPanel", "assistMode", Panel_AssistMode);
		Panel_TooltipTarget = FieldResolver.Field("UiSettingGameplayPanel", "_ErA", Panel_TooltipTarget);
		Panel_DamageNumbers = FieldResolver.Field("UiSettingGameplayPanel", "damageNumbers", Panel_DamageNumbers);
		C2d_Id = FieldResolver.Field("Constrained2D", "Id", C2d_Id);
		Bar_Self = FieldResolver.Field("UiSettingsMultiselectorBar", "self", Bar_Self);
		Bar_Buttons = FieldResolver.Field("UiSettingsMultiselectorBar", "buttons", Bar_Buttons);
		Bar_DisabledElements = FieldResolver.Field("UiSettingsMultiselectorBar", "disabledElements", Bar_DisabledElements);
		Bar_ActiveElements = FieldResolver.Field("UiSettingsMultiselectorBar", "activeElements", Bar_ActiveElements);
		Bar_TitleTexts = FieldResolver.Field("UiSettingsMultiselectorBar", "titleTexts", Bar_TitleTexts);
		Bar_OnValueChanged = FieldResolver.Field("UiSettingsMultiselectorBar", "_pRA", Bar_OnValueChanged);
		Bar_Index = FieldResolver.Field("UiSettingsMultiselectorBar", "_PRA", Bar_Index);
		Bar_Value = FieldResolver.Field("UiSettingsMultiselectorBar", "_qRA", Bar_Value);
		FastText_TextParameters = FieldResolver.Field("FastText", "textParameters", FastText_TextParameters);
		TextParameters_Size = FieldResolver.Between("TextParameters_Size", FastText_TextParameters, FieldResolver.Lookup("FastText", "fontSize"), TextParameters_Size);
		Singleton_Tooltip = FieldResolver.Field("CoreScene", "LayerCanvasTextToolTip", Singleton_Tooltip);
	}
}
