using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TOTS_ModdingTools;
using TOTS_ModdingTools.Helpers;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using ModdingTools;
using TMPro;
using TotS;
using TotS.Lorebook;
using TotS.UI;
using TotS.UI.Rebinding;
using UnityEngine;
using UnityEngine.UI;
using PluginInfo = BepInEx.PluginInfo;

[HarmonyPatch]
public static class MainMenuPatches
{
    public const string ModsSectionName = "Mods Settings Section";
    public const string ModsButtonName = "Mods ModeSelectorButton";

    [HarmonyPatch(typeof(LorebookSettingsUI), nameof(LorebookSettingsUI.OpenSection))]
    [HarmonyPrefix]
    private static bool LorebookSettingsUI_Start(LorebookSettingsUI __instance)
    {
        APILogger.LogInfo($"LorebookSettingsUI_Start");
        // Setup Header Toggle
        ModeSelectorUI container = __instance.gameObject.GetComponentInChildren<ModeSelectorUI>(true);

        ModeSelectorButton templateButton = container.m_ModeButtons[0];
        if (templateButton == null)
        {
            APILogger.LogError("ModeSelectorButton not found in LorebookSettingsUI");
            return true;
        }

        // OpenSection runs every time the settings screen is opened, so bail out if the tab was
        // already appended - otherwise it is duplicated once per open.
        if (container.m_ModeButtons.Any(a => a != null && a.gameObject.name == ModsButtonName))
        {
            APILogger.LogInfo("Mods settings section already present, skipping setup.");
            return true;
        }

        Transform lastChild = templateButton.transform.parent.GetChild(templateButton.transform.parent.childCount - 1);

        ModeSelectorButton newHeaderButton = GameObject.Instantiate(templateButton, templateButton.transform.parent);
        newHeaderButton.gameObject.name = ModsButtonName;
        newHeaderButton.m_Icon.sprite = ModsSettingsSection.GetModsIcon();
        newHeaderButton.m_Icon.preserveAspect = true;
        LocalizedText[] localizedTexts = newHeaderButton.gameObject.SafeGetComponentsInChildren<LocalizedText>(true);
        foreach (LocalizedText text in localizedTexts)
        {
            text.enabled = false;
        }
        TMP_Text tmpText = newHeaderButton.gameObject.SafeGetComponentInChildren<TMP_Text>(true);
        APILogger.LogInfo($"tmpText = {tmpText.FullName()}");
        tmpText.SetText("Mods");


        newHeaderButton.m_Button.onClick.RemoveAllListeners();

        int index = container.m_ModeButtons.Length;
        newHeaderButton.m_Button.onClick.AddListener(() =>
        {
            __instance.SelectSettingSection(index);
        });

        lastChild.SetAsLastSibling();
        container.m_ModeButtons = container.m_ModeButtons.ForceAdd(newHeaderButton);


        // Setup section
        GameObject keyboardSection = __instance.m_AllOptionSections[1];
        GameObject modSection = GameObject.Instantiate(keyboardSection, keyboardSection.transform.parent);
        modSection.name = ModsSectionName;
        GameObject.Destroy(modSection.GetComponent<GamepadControlsUI>());
        GameObject.Destroy(modSection.GetComponent<RebindingControlsUI>());
        ModsSettingsSection section = modSection.AddComponent<ModsSettingsSection>();

        __instance.m_AllOptionSections = __instance.m_AllOptionSections.ForceAdd(modSection);
        return true;
    }
}

public class ModsSettingsSection : MonoBehaviour, ISettingsSection
{
    public List<GameObject> ScrollableObjects => m_Buttons;
    public bool IsDefaultToggleButtonEnabled => true;

    private TotSScrollRect m_ScrollRect;
    private List<GameObject> m_Buttons;
    private LorebookSettingsUI m_SettingsUI;

    private GameObject m_HeaderText;
    private GameObject m_Toggle;
    private GameObject m_Slider;
    private GameObject m_Dropdown;
    private GameObject m_InputField;

    /// <summary>
    /// Inactive parent every template is cloned under, so a clone is configured before Unity runs
    /// its Awake/OnEnable - see <see cref="CloneAtRest"/>.
    /// </summary>
    private GameObject m_TemplateHolder;

    private void Awake()
    {
        m_SettingsUI = GetComponentInParent<LorebookSettingsUI>();
        m_ScrollRect = m_SettingsUI.GetComponentInChildren<TotSScrollRect>(true);

        m_Buttons = new List<GameObject>();

        int childCount = transform.childCount;
        while(childCount > 0)
        {
            Transform child = transform.GetChild(--childCount);
            if (child.gameObject.name.Contains("Header") && m_HeaderText == null)
            {
                APILogger.LogInfo("Found Header: " + child.gameObject.name);
                m_HeaderText = child.gameObject;
            }
            else if (child.gameObject.name.Contains("Toggle") && m_Toggle == null)
            {
                APILogger.LogInfo("Found Toggle: " + child.gameObject.name);
                m_Toggle = child.gameObject;
            }
            else if (child.gameObject.name.Contains("Slider") && m_Slider == null)
            {
                APILogger.LogInfo("Found Slider: " + child.gameObject.name);
                m_Slider = child.gameObject;
            }
            else
            {
                Destroy(child.gameObject);
            }
        }

        m_TemplateHolder = new GameObject("Templates", typeof(RectTransform));
        m_TemplateHolder.SetActive(false);
        m_TemplateHolder.transform.SetParent(transform, false);
        foreach (GameObject template in new[] { m_HeaderText, m_Toggle, m_Slider })
        {
            if (template != null)
            {
                template.transform.SetParent(m_TemplateHolder.transform, false);
            }
        }

        GameplayUI gameplayUI = m_SettingsUI.SafeGetComponentInChildren<GameplayUI>(true);
        if (gameplayUI != null)
        {
            foreach (Transform child in gameplayUI.m_ContentRect as Transform)
            {
                if (child.gameObject.name.Contains("Dropdown"))
                {
                    if (m_Dropdown == null)
                    {
                        m_Dropdown = child.gameObject;

                        m_InputField = CreateInputField(null, m_Dropdown);
                    }
                }
            }
        }

        PopulateMods();
    }

    /// <summary>
    /// Clones a widget template, parents it under this section, names it after the config entry and
    /// activates it. Every template is disabled on the section (or lives on an inactive UI), so the
    /// clone must be explicitly enabled or the widget never shows up.
    /// </summary>
    private GameObject InstantiateWidget(GameObject template, ConfigEntryBase entry, bool registerAsSelectable)
    {
        if (template == null)
        {
            APILogger.LogError($"No template available to build a widget for {entry.Definition.Key}!");
            return null;
        }

        GameObject clone = CloneAtRest(template);
        clone.name = entry.Definition.Key;
        clone.SetActive(true);
        DisableLocalization(clone);

        if (registerAsSelectable)
        {
            m_Buttons.Add(clone);
        }

        return clone;
    }

    /// <summary>
    /// Clones a live widget as if it came from a prefab: parked under the inactive holder so none
    /// of its components run Awake yet, with every intro-tweened child put back at rest, then moved
    /// into the section. The game's settings rows slide their Content child in from 20px below
    /// (<see cref="IntroTween"/>), and that tween records its destination in Awake from wherever the
    /// transform happens to be. A clone taken from a template that was mid-slide, or that had been
    /// reset by a tab change, kept the offset for good and drew over the row beneath it - which
    /// rows were affected depended on which tabs had been opened and how quickly.
    /// </summary>
    private GameObject CloneAtRest(GameObject template)
    {
        GameObject clone = CloneParked(template);
        clone.transform.SetParent(transform, false);
        return clone;
    }

    /// <summary>
    /// The first half of <see cref="CloneAtRest"/>: the clone stays under the inactive holder, for
    /// templates of our own.
    /// </summary>
    private GameObject CloneParked(GameObject template)
    {
        GameObject clone = Instantiate(template, m_TemplateHolder.transform);
        foreach (IntroTween tween in clone.GetComponentsInChildren<IntroTween>(true))
        {
            // Every intro-tweened part of a settings row is a stretched overlay anchored at (0,0)
            // and scale 1 - the tween only ever moves it away from there.
            RectTransform rect = tween.transform as RectTransform;
            if (rect == null)
            {
                continue;
            }

            rect.anchoredPosition3D = Vector3.zero;
            rect.localScale = Vector3.one;
        }

        // A tab button grows while it is the selected tab, and the clone copies that scale.
        clone.transform.localScale = Vector3.one;
        return clone;
    }

    /// <summary>
    /// Disables (rather than destroys) every LocalizedText on a clone. Destroy is deferred to the end
    /// of the frame, so a destroyed localizer would still overwrite the label set below it.
    /// </summary>
    private static void DisableLocalization(GameObject go)
    {
        LocalizedText[] localizedTexts = go.GetComponentsInChildren<LocalizedText>(true);
        if (localizedTexts == null)
        {
            return;
        }

        foreach (LocalizedText text in localizedTexts)
        {
            text.enabled = false;
        }
    }

    /// <summary>
    /// Gives the created input field a visible box. Prefers an explicitly supplied sprite, otherwise
    /// copies the source dropdown's background so the field matches the rest of the settings widgets,
    /// and falls back to a plain translucent panel if the template has no background of its own.
    /// </summary>
    private static void ApplyInputFieldBackground(Image target, Sprite background, Image source)
    {
        target.raycastTarget = true;

        if (background != null)
        {
            target.sprite = background;
            target.type = Image.Type.Sliced;
            target.color = Color.white;
            return;
        }

        if (source != null && source.sprite != null)
        {
            target.sprite = source.sprite;
            target.type = source.type;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            target.material = source.material;
            target.color = source.color;
            return;
        }

        // Nothing to copy - a flat panel still reads as an editable field.
        APILogger.LogWarning("No dropdown background sprite to copy, falling back to a flat input field background.");
        target.sprite = null;
        target.type = Image.Type.Simple;
        target.color = new Color(0f, 0f, 0f, 0.25f);
    }

    private GameObject CreateInputField(Sprite background, GameObject dropdownTemplate)
    {
        GameObject clone = CloneParked(dropdownTemplate);
        clone.name = "InputField Template";

        GameObject findChild = clone.FindChild("DetailsPanel", false);
        if (findChild != null)
        {
            GameObject.Destroy(findChild);
        }

        // The dropdown behaviour is repurposed as an input field, so silence the components that
        // would otherwise keep driving or consuming clicks on the caption area.
        TMP_Dropdown sourceDropdown = clone.GetComponentInChildren<TMP_Dropdown>(true);
        Image sourceBackground = null;
        if (sourceDropdown != null)
        {
            // Grab the dropdown's own box art before it is disabled - without it the input field
            // renders as bare text with nothing marking it out as editable.
            sourceBackground = sourceDropdown.targetGraphic as Image;
            if (sourceBackground == null)
            {
                sourceBackground = sourceDropdown.GetComponent<Image>();
            }
            sourceDropdown.enabled = false;
        }
        LocalizedDropdown sourceLocalizedDropdown = clone.GetComponentInChildren<LocalizedDropdown>(true);
        if (sourceLocalizedDropdown != null)
        {
            sourceLocalizedDropdown.enabled = false;
        }

        RectTransform DropdownContainer = clone.FindChild("Content/Dropdown/Dropdown/Content/Template").transform.GetRectTransform();
        foreach (Transform transform in DropdownContainer.parent)
        {
            transform.gameObject.SetActive(false);
        }

        GameObject inputField = new GameObject("InputField (Created)");
        inputField.transform.SetParent(DropdownContainer.parent);
        inputField.layer = LayerMask.NameToLayer("UI");
        RectTransform rectTransform = inputField.AddComponent<RectTransform>();
        rectTransform.anchorMin = new Vector2(0, 0);
        rectTransform.anchorMax = new Vector2(1, 1);
        rectTransform.offsetMin = new Vector2(0, 0);
        rectTransform.offsetMax = new Vector2(0, 0);
        rectTransform.localScale = Vector3.one;
        rectTransform.localRotation = Quaternion.identity;
        rectTransform.localPosition = Vector3.zero;

        inputField.AddComponent<CanvasRenderer>();
        Image inputFieldImage = inputField.AddComponent<Image>();
        ApplyInputFieldBackground(inputFieldImage, background, sourceBackground);
        TMP_InputField field = inputField.AddComponent<TMP_InputField>();
        field.targetGraphic = inputFieldImage;

        GameObject textArea = new GameObject("Text Area");
        textArea.transform.SetParent(inputField.transform);
        textArea.layer = LayerMask.NameToLayer("UI");
        RectTransform textAreaRectTransform = textArea.AddComponent<RectTransform>();
        textAreaRectTransform.anchorMin = new Vector2(0, 0);
        textAreaRectTransform.anchorMax = new Vector2(1, 1);
        textAreaRectTransform.anchoredPosition = new Vector2(0, 0);
        textAreaRectTransform.offsetMin = new Vector2(10, 6);
        textAreaRectTransform.offsetMax = new Vector2(-10, -7);
        textAreaRectTransform.localPosition = Vector3.zero;
        textAreaRectTransform.localRotation = Quaternion.identity;
        textAreaRectTransform.localScale = Vector3.one;
        textArea.AddComponent<RectMask2D>();

        GameObject placeholder = new GameObject("Placeholder");
        placeholder.transform.SetParent(textArea.transform);
        placeholder.layer = LayerMask.NameToLayer("UI");
        RectTransform placeholderRectTransform = placeholder.AddComponent<RectTransform>();
        placeholderRectTransform.anchorMin = new Vector2(0, 0);
        placeholderRectTransform.anchorMax = new Vector2(0.9f, 1);
        placeholderRectTransform.anchoredPosition = new Vector2(0, 0);
        placeholderRectTransform.offsetMin = new Vector2(0, 0);
        placeholderRectTransform.offsetMax = new Vector2(0, 0);
        placeholderRectTransform.localPosition = Vector3.zero;
        placeholderRectTransform.localRotation = Quaternion.identity;
        placeholderRectTransform.localScale = Vector3.one;
        placeholder.AddComponent<CanvasRenderer>();
        TextMeshProUGUI placeHolderText = placeholder.AddComponent<TextMeshProUGUI>();
        placeHolderText.color = new Color(1,1,1, 0.5f);
        placeHolderText.fontSize = 24;
        placeHolderText.text = "Enter text...";
        placeHolderText.fontStyle = FontStyles.Italic;
        placeHolderText.alignment = TextAlignmentOptions.Center;
        LayoutElement placeHolderElement = placeholder.AddComponent<LayoutElement>();
        placeHolderElement.ignoreLayout = true;

        GameObject text = new GameObject("Text");
        text.transform.SetParent(textArea.transform);
        text.layer = LayerMask.NameToLayer("UI");
        RectTransform textRectTransform = text.AddComponent<RectTransform>();
        textRectTransform.anchorMin = new Vector2(0, 0);
        textRectTransform.anchorMax = new Vector2(1, 1);
        textRectTransform.anchoredPosition = new Vector2(0, 0);
        textRectTransform.offsetMin = new Vector2(0, 0);
        textRectTransform.offsetMax = new Vector2(0, 0);
        textRectTransform.localPosition = Vector3.zero;
        textRectTransform.localRotation = Quaternion.identity;
        textRectTransform.localScale = Vector3.one;
        text.AddComponent<CanvasRenderer>();
        TextMeshProUGUI typedText = text.AddComponent<TextMeshProUGUI>();
        typedText.fontSize = 24;
        typedText.extraPadding = true;
        typedText.alignment = TextAlignmentOptions.Center;

        field.textViewport = textAreaRectTransform;
        field.textComponent = text.GetComponent<TMP_Text>();
        field.placeholder = placeholder.GetComponent<TMP_Text>();

        var label = dropdownTemplate.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label != null) {
            typedText.color = label.color;
            placeHolderText.color = new Color(label.color.r, label.color.g, label.color.b, 0.5f);
        }

        return clone;
    }

    public void OpenSettingsSection()
    {
        ToggleDefaultButton(true);
        m_ScrollRect.content = transform as RectTransform;

    }

    public bool CloseSettingsSection()
    {
        return true;
    }

    public void RestoreDefaultSettings()
    {

    }

    public void UpdateSelectables(List<GameObject> selectables)
    {
        m_Buttons.AddRange(selectables);
        m_SettingsUI.UpdateSelectables(m_Buttons);
    }

    public void ToggleDefaultButton(bool enable)
    {

    }

    public class ModEntry
    {
        public string ModName;
        public PluginInfo Plugin;
        public ConfigFile ConfigFile;
    }

    /// <summary>Adds an action without creating a persisted configuration entry.</summary>
    private void AddActionButton(string label, Action action, ConfigButtonIcon icon)
    {
        ModeSelectorUI selector = m_SettingsUI.GetComponentInChildren<ModeSelectorUI>(true);
        Button template = selector.m_ModeButtons[0].m_Button;
        Button button = CloneAtRest(template.gameObject).GetComponent<Button>();
        button.gameObject.name = label;
        // Replace the event itself, including any serialized listeners inherited from the template.
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() => action());
        DisableLocalization(button.gameObject);
        TMP_Text caption = button.GetComponentInChildren<TMP_Text>(true);
        caption.text = label;
        ModeSelectorButton modeButton = button.GetComponent<ModeSelectorButton>();
        Image iconImage = modeButton.m_Icon;
        iconImage.sprite = icon == ConfigButtonIcon.ExternalLink ? GetExternalLinkIcon() : null;
        iconImage.enabled = icon == ConfigButtonIcon.ExternalLink;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        button.interactable = true;
        LayoutElement layout = button.GetComponent<LayoutElement>();
        if (layout == null) layout = button.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = 48f;
        layout.preferredHeight = 48f;
        button.gameObject.SetActive(true);
        m_Buttons.Add(button.gameObject);
    }

    private static Sprite externalLinkIcon;
    private static Sprite modsIcon;

    internal static Sprite GetModsIcon()
    {
        if (modsIcon == null) modsIcon = LoadButtonIcon("ModsIcon");
        return modsIcon;
    }

    private static Sprite GetExternalLinkIcon()
    {
        if (externalLinkIcon == null) externalLinkIcon = LoadButtonIcon("ExternalLink");
        return externalLinkIcon;
    }

    private static Sprite LoadButtonIcon(string name)
    {
        using (var stream = typeof(ConfigButtonAttribute).Assembly.GetManifestResourceStream("TOTS_ModdingTools." + name + ".png"))
        using (var buffer = new System.IO.MemoryStream())
        {
            stream.CopyTo(buffer);
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(buffer.ToArray());
            texture.hideFlags = HideFlags.HideAndDontSave;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }

    private void AddConfigButtons(ModEntry mod)
    {
        // Scan each plugin instance, rather than its assembly: multiple mods can share an assembly.
        // Walking declared methods also includes private methods on a plugin's base classes.
        HashSet<MethodInfo> overrides = new HashSet<MethodInfo>();
        for (Type type = mod.Plugin.Instance.GetType(); type != null && type != typeof(BepInEx.BaseUnityPlugin);
             type = type.BaseType)
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                         BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                         .OrderBy(m => m.MetadataToken))
            {
                if (method.IsVirtual && !overrides.Add(method.GetBaseDefinition())) continue;
                ConfigButtonAttribute attribute = method.GetCustomAttribute<ConfigButtonAttribute>(true);
                if (attribute == null) continue;
                if (method.ContainsGenericParameters || method.ReturnType != typeof(void) ||
                    method.GetParameters().Length != 0 ||
                    method.IsDefined(typeof(System.Runtime.CompilerServices.AsyncStateMachineAttribute), false))
                {
                    APILogger.LogWarning($"Config button {mod.ModName}.{method.Name} must be a non-generic, synchronous parameterless void method.");
                    continue;
                }

                AddActionButton(attribute.Label, () =>
                {
                    try
                    {
                        method.Invoke(method.IsStatic ? null : mod.Plugin.Instance, null);
                    }
                    catch (Exception e)
                    {
                        Exception cause = e is TargetInvocationException invocation ? invocation.InnerException ?? e : e;
                        APILogger.LogError($"Config button {mod.ModName}.{method.Name} failed: {cause}");
                    }
                }, attribute.Icon);
            }
        }
    }

    private void PopulateMods()
    {
        APILogger.LogInfo("Populating Mods Settings Section");
        List<ModEntry> mods = new List<ModEntry>();

        foreach (KeyValuePair<string, PluginInfo> pair in Chainloader.PluginInfos)
        {
            string key = pair.Key;
            if (key.Contains("bepinex", StringComparison.OrdinalIgnoreCase))
            {
                APILogger.LogInfo($"Ignoring plugin: {key}");
                continue;
            }

            if (pair.Value == null || pair.Value.Instance == null)
            {
                APILogger.LogWarning($"Plugin {key} has no loaded instance, skipping.");
                continue;
            }

            mods.Add(new ModEntry()
            {
                ModName = GetModName(pair.Value),
                Plugin = pair.Value,
                ConfigFile = pair.Value.Instance.Config
            });
        }
        mods = mods.OrderBy(a=> a.ModName).ToList();

        foreach (ModEntry mod in mods)
        {
            APILogger.LogInfo($"Plugin Name: {mod.ModName}");
            string modName = mod.ModName;
            Version modVersion = null;
            if (mod.Plugin != null)
            {
                PluginInfoExtensions.PluginManifest manifest = mod.Plugin.Manifest();

                modVersion = manifest != null && manifest.ManifestVersion() != null
                    ? manifest.ManifestVersion()
                    : mod.Plugin.Metadata.Version;
            }

            GameObject go = CloneAtRest(m_HeaderText);
            go.SetActive(true);
            DisableLocalization(go);

            go.SafeGetComponentInChildren<TMP_Text>().text = modVersion != null
                ? $"{modName} v{modVersion}"
                : modName;

            AddConfigButtons(mod);

            ConfigFile file = mod.ConfigFile;
            if (file == null)
            {
                // Skip this mod only - the remaining mods still need their entries built.
                continue;
            }

            // Go through all keys in the config file
            APILogger.LogInfo($"Config file for {modName} has {file.Keys.Count} entries.");
            foreach (ConfigEntryBase entry in file.GetConfigEntries())
            {
                APILogger.LogInfo($"Config entry: {entry.Definition.Key} ({entry.SettingType.FullName})");
                Type entrySettingType = entry.SettingType;
                AcceptableValueBase acceptableValues = entry.Description.AcceptableValues;
                if (acceptableValues != null && acceptableValues.GetType().IsGenericType)
                {
                    Type acceptableValuesDefinition = acceptableValues.GetType().GetGenericTypeDefinition();
                    APILogger.LogInfo($"Acceptable values for {entry.Definition.Key}: {acceptableValues.GetType().FullName}");
                    if (acceptableValuesDefinition == typeof(AcceptableValueList<>))
                    {
                        // Dropdown of all possible choices. The backing array is TValue[] - for an enum
                        // entry that is TEnum[], not string[] - so enumerate it weakly and key the
                        // options off ToString().
                        IEnumerable arrayOfObjects = acceptableValues.GetType()
                            .GetProperty("AcceptableValues")
                            .GetGetMethod()
                            .Invoke(acceptableValues, null) as IEnumerable;

                        if (arrayOfObjects != null)
                        {
                            Dictionary<string, object> values = new();
                            foreach (object value in arrayOfObjects)
                            {
                                values[value.ToString()] = value;
                            }

                            Dropdown(entrySettingType, values, entry);
                            continue;
                        }

                        APILogger.LogError($"Could not read acceptable values for {entry.Definition.Key}");
                    }
                    else if (acceptableValuesDefinition == typeof(AcceptableValueRange<>))
                    {
                        // Slider
                        if (entrySettingType == typeof(int))
                        {
                            int min = (int)acceptableValues.GetType().GetProperty("MinValue").GetValue(acceptableValues);
                            int max = (int)acceptableValues.GetType().GetProperty("MaxValue").GetValue(acceptableValues);
                            AddIntSlider(entry, min, max);
                            continue;
                        }
                        else if (entrySettingType == typeof(float))
                        {
                            float min = (float)acceptableValues.GetType().GetProperty("MinValue").GetGetMethod().Invoke(acceptableValues, null);
                            float max = (float)acceptableValues.GetType().GetProperty("MaxValue").GetGetMethod().Invoke(acceptableValues, null);
                            AddFloatSlider(entry, min, max);
                            continue;
                        }
                    }
                    else
                    {
                        APILogger.LogError($"Unsupported acceptableValues type {acceptableValues.GetType().FullName} for {entry.Definition.Key}");
                    }
                }
                else if (acceptableValues != null)
                {
                    APILogger.LogWarning($"Unsupported acceptableValues type {acceptableValues.GetType().FullName} for {entry.Definition.Key}, falling back to the plain type widget.");
                }

                if (entrySettingType == typeof(bool))
                {
                    // Toggle
                    AddToggle(entry);
                }
                else if (IsInputFieldType(entrySettingType))
                {
                    // InputField - strings plus every numeric type BepInEx can serialize
                    AddInputField(entry);
                }
                else if (entrySettingType.IsEnum)
                {
                    // Dropdown
                    EnumDropdown(entrySettingType, entry);
                }
                else
                {
                    // Label saying what the type is
                    AddUnknownType(entry);
                }
            }

            APILogger.LogInfo("Finished populating config entries for " + modName);
        }

        m_SettingsUI.UpdateSelectables(m_Buttons);
    }

    private void AddUnknownType(ConfigEntryBase entry)
    {
        APILogger.LogError($"Unsupported type {entry.SettingType.FullName} for {entry.Definition.Key}");

        GameObject go = InstantiateWidget(m_HeaderText, entry, false);
        if (go == null)
        {
            return;
        }

        go.SafeGetComponentInChildren<TMP_Text>().text = $"{entry.Definition.Key} ({entry.SettingType.Name})";
    }

    /// <summary>
    /// True for every setting type that can be edited as free text: strings and all of the numeric
    /// types BepInEx can serialize (not just int/float - double, long, decimal, ... all land here).
    /// </summary>
    private static bool IsInputFieldType(Type type)
    {
        switch (Type.GetTypeCode(type))
        {
            case TypeCode.String:
            case TypeCode.SByte:
            case TypeCode.Byte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Int32:
            case TypeCode.UInt32:
            case TypeCode.Int64:
            case TypeCode.UInt64:
            case TypeCode.Single:
            case TypeCode.Double:
            case TypeCode.Decimal:
                // Enums report their underlying integral TypeCode, but they get a dropdown instead.
                return !type.IsEnum;
            default:
                return false;
        }
    }

    private static bool IsWholeNumberType(Type type)
    {
        switch (Type.GetTypeCode(type))
        {
            case TypeCode.SByte:
            case TypeCode.Byte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Int32:
            case TypeCode.UInt32:
            case TypeCode.Int64:
            case TypeCode.UInt64:
                return true;
            default:
                return false;
        }
    }

    private void AddInputField(ConfigEntryBase entry)
    {
        Type settingType = entry.SettingType;
        bool isString = settingType == typeof(string);

        TMP_InputField.ContentType contentType;
        if (isString)
        {
            contentType = TMP_InputField.ContentType.Standard;
        }
        else if (IsWholeNumberType(settingType))
        {
            contentType = TMP_InputField.ContentType.IntegerNumber;
        }
        else
        {
            contentType = TMP_InputField.ContentType.DecimalNumber;
        }

        GameObject clone = InstantiateWidget(m_InputField, entry, true);
        if (clone == null)
        {
            return;
        }

        Transform label = clone.transform.Find("Content/Text (TMP)");
        if (label != null)
        {
            label.SafeGetComponent<TMP_Text>().text = entry.Definition.Key;
        }

        TMP_InputField input = clone.SafeGetComponentInChildren<TMP_InputField>(true);
        input.contentType = contentType;
        if (isString)
        {
            TMP_Text tmpText = input.FindChild<TMP_Text>("Text Area/Text");
            tmpText.alignment = TextAlignmentOptions.Left;
        }

        input.SetTextWithoutNotify(FormatValue(entry.BoxedValue));

        if (isString)
        {
            // Strings are always valid, so commit as the user types.
            input.onValueChanged.AddListener((value) =>
            {
                APILogger.LogInfo($"Setting {entry.Definition.Key} to {value}");
                entry.BoxedValue = value;
            });
        }
        else
        {
            // Numbers only commit once editing finishes - intermediate text such as "", "-" or "."
            // is not parseable and must not throw or clobber the stored value.
            input.onEndEdit.AddListener((value) =>
            {
                if (TryParseValue(value, settingType, out object parsed))
                {
                    APILogger.LogInfo($"Setting {entry.Definition.Key} to {parsed}");
                    entry.BoxedValue = parsed;
                }
                else
                {
                    APILogger.LogWarning($"'{value}' is not a valid {settingType.Name} for {entry.Definition.Key}, reverting.");
                }

                // BoxedValue clamps to the entry's acceptable values, so always re-read it.
                input.SetTextWithoutNotify(FormatValue(entry.BoxedValue));
            });
        }
    }

    /// <summary>
    /// Parses with the invariant culture to match how BepInEx serializes config values - a
    /// comma-decimal locale would otherwise fail to round-trip floats.
    /// </summary>
    private static bool TryParseValue(string text, Type type, out object value)
    {
        value = null;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (type == typeof(string))
        {
            value = text;
            return true;
        }

        try
        {
            // Covers every numeric TypeCode uniformly, and rejects overflow as well as bad input.
            value = Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string FormatValue(object value)
    {
        if (value is IFormattable formattable)
        {
            return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        return value == null ? string.Empty : value.ToString();
    }

    private void AddFloatSlider(ConfigEntryBase entry, float min, float max)
    {
        GameObject slider = InstantiateWidget(m_Slider, entry, true);
        if (slider == null)
        {
            return;
        }

        TMP_Text label = slider.FindChild<TMP_Text>("Content/Text (TMP)");
        Slider sliderComponent = slider.SafeGetComponentInChildren<Slider>();
        sliderComponent.wholeNumbers = false;
        sliderComponent.minValue = min;
        sliderComponent.maxValue = max;
        sliderComponent.onValueChanged.AddListener((value) =>
        {
            entry.BoxedValue = value;
            SetSliderLabel(label, entry);
        });

        sliderComponent.SetValueWithoutNotify(Convert.ToSingle(entry.BoxedValue, CultureInfo.InvariantCulture));
        SetSliderLabel(label, entry);
    }

    private void AddIntSlider(ConfigEntryBase entry, int min, int max)
    {
        GameObject slider = InstantiateWidget(m_Slider, entry, true);
        if (slider == null)
        {
            return;
        }

        TMP_Text label = slider.FindChild<TMP_Text>("Content/Text (TMP)");
        Slider sliderComponent = slider.SafeGetComponentInChildren<Slider>();
        sliderComponent.wholeNumbers = true;
        sliderComponent.minValue = min;
        sliderComponent.maxValue = max;
        sliderComponent.onValueChanged.AddListener((value) =>
        {
            entry.BoxedValue = (int)value;
            SetSliderLabel(label, entry);
        });

        sliderComponent.SetValueWithoutNotify(Convert.ToInt32(entry.BoxedValue));
        SetSliderLabel(label, entry);
    }

    private static void SetSliderLabel(TMP_Text label, ConfigEntryBase entry)
    {
        if (label == null)
        {
            return;
        }

        label.text = entry.Definition.Key + " (" + entry.BoxedValue + ")";
    }

    private void AddToggle(ConfigEntryBase entry)
    {
        GameObject toggle = InstantiateWidget(m_Toggle, entry, true);
        if (toggle == null)
        {
            return;
        }

        toggle.SafeGetComponentInChildren<TMP_Text>().text = entry.Definition.Key;

        Toggle toggleComponent = toggle.SafeGetComponentInChildren<Toggle>();
        // Inherited from the template, a shared ToggleGroup would make every config toggle
        // mutually exclusive.
        toggleComponent.group = null;
        toggleComponent.onValueChanged.AddListener((value) =>
        {
            entry.BoxedValue = value;
        });

        toggleComponent.SetIsOnWithoutNotify(entry.BoxedValue is bool b && b);
    }

    private void Dropdown<K,V>(Type type, Dictionary<K,V> values, ConfigEntryBase entry)
    {
        List<string> keys = values.Keys.Select(a=>a.ToString()).ToList();
        List<V> valuesList = values.Keys.Select(a=>values[a]).ToList();

        if (keys.Count == 0)
        {
            APILogger.LogError($"No dropdown options for {entry.Definition.Key}");
            return;
        }

        GameObject dropdown = InstantiateWidget(m_Dropdown, entry, true);
        if (dropdown == null)
        {
            return;
        }

        GameObject findChild = dropdown.FindChild("DetailsPanel", false);
        if (findChild != null)
        {
            GameObject.Destroy(findChild);
        }

        Transform label = dropdown.transform.Find("Content/Text (TMP)");
        if (label != null)
        {
            label.SafeGetComponent<TMP_Text>().text = entry.Definition.Key;
        }

        TMP_Dropdown dropdownComponent = dropdown.FindChild("Content").SafeGetComponentInChildren<TMP_Dropdown>(true);
        dropdownComponent.ClearOptions();
        dropdownComponent.AddOptions(keys);
        dropdownComponent.onValueChanged.AddListener((value) =>
        {
            if (value < 0 || value >= valuesList.Count)
            {
                return;
            }

            entry.BoxedValue = valuesList[value];
        });

        int i = valuesList.FindIndex(a => Equals(a, entry.BoxedValue));
        if (i < 0)
        {
            APILogger.LogWarning($"Current value '{entry.BoxedValue}' of {entry.Definition.Key} is not one of its acceptable values, defaulting to '{keys[0]}'.");
            i = 0;
        }

        APILogger.LogInfo("Setting dropdown value for " + entry.Definition.Key + " to " + i);
        dropdownComponent.SetValueWithoutNotify(i);

        LocalizedDropdown localizedDropdown = dropdown.SafeGetComponentInChildren<LocalizedDropdown>(true);
        if (localizedDropdown != null)
        {
            localizedDropdown.Value = i;
            localizedDropdown.SetCaptionLocalizationKey(keys[i]);
        }
    }

    private void EnumDropdown(Type type, ConfigEntryBase entry)
    {
        Dictionary<string, object> values = new();
        foreach (Enum value in Enum.GetValues(type))
        {
            values[value.ToString()] = value;
        }
        Dropdown(type, values, entry);
    }

    internal static string GetModName(PluginInfo plugin)
    {
        PluginInfoExtensions.PluginManifest manifest = plugin.Manifest();
        string modName = manifest != null ? manifest.name : plugin.Metadata.Name;
        return modName;
    }
}
