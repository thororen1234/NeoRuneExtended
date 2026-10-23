using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using NeoRuneExtended.Assets;

namespace NeoRuneExtended.Compiler;

internal static class ModSettings
{
	public static List<ModSettingData> Read(ModCompiler mod, INamedTypeSymbol modActor, List<ModTranslationData> translations)
	{
		List<ModSettingData> list = new List<ModSettingData>();
		HashSet<string> ids = new HashSet<string>();
		// Checked once every setting is known: what show-if conditions and translations name must exist.
		List<(ModSettingData Setting, Location? At)> shown = new List<(ModSettingData, Location)>();
		List<(AttributeData Attribute, Location? At)> translated = new List<(AttributeData, Location)>();
		foreach (AttributeData attribute in modActor.GetAttributes())
		{
			AttributeData a = attribute;
			INamedTypeSymbol attributeClass = a.AttributeClass;
			if (attributeClass == null)
			{
				continue;
			}
			INamedTypeSymbol containingType = attributeClass.ContainingType;
			if (containingType == null || !(containingType.Name == "ModSetting") || containingType.ContainingNamespace.ToDisplayString() != "NeoRune")
			{
				continue;
			}
			Location at = a.ApplicationSyntaxReference?.GetSyntax().GetLocation();
			if (attributeClass.Name == "TranslationAttribute")
			{
				translated.Add((a, at));
				continue;
			}
			string description = named<string>("Description", null);
			List<ModSettingData> list2 = list;
			ModSettingData item;
			switch (attributeClass.Name)
			{
			case "SideEndAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.SideEnd
				};
				break;
			case "HeadingAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Heading,
					Label = arg(0),
					Description = description
				};
				break;
			case "TextAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Text,
					Label = arg(0),
					Description = description
				};
				break;
			case "SpacerAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Spacer,
					Height = ((a.ConstructorArguments[0].Value is double num) ? num : 16.0)
				};
				break;
			case "ToggleAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Toggle,
					Id = id(0),
					Label = arg(1),
					Description = description,
					DefaultOn = named<bool>("Default", fallback: false)
				};
				break;
			case "SliderAttribute":
				item = Slider(a, id(0), arg(1), description, at);
				break;
			case "SelectAttribute":
				item = Select(id(0), arg(1), description, a.ConstructorArguments[2].Values.Select((TypedConstant v) => (v.Value as string) ?? "").ToArray(), named<int>("Default", 0), at);
				break;
			case "UrlButtonAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.UrlButton,
					Label = arg(0),
					Url = arg(1),
					ButtonText = named<string>("ButtonText", null),
					Description = description
				};
				break;
			case "EventButtonAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.EventButton,
					Id = id(0),
					Label = arg(1),
					ButtonText = named<string>("ButtonText", null),
					Description = description
				};
				break;
			case "KeybindAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Keybind,
					Id = id(0),
					Label = arg(1),
					Description = description,
					DefaultKey = named<string>("Default", null),
					SecondaryKey = named<string>("Secondary", null)
				};
				break;
			case "TextInputAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.TextInput,
					Id = id(0),
					Label = arg(1),
					Description = description,
					DefaultText = named<string>("Default", null),
					Placeholder = named<string>("Placeholder", null)
				};
				break;
			case "ColourAttribute":
			{
				string text = named<string>("Default", null);
				item = new ModSettingData
				{
					Type = ModSettingType.Colour,
					Id = id(0),
					Label = arg(1),
					Description = description,
					HexInput = named<bool>("HexInput", fallback: false),
					DefaultColour = ((text != null) ? LinearColour(text, at) : null),
					// Checked here so a bad colour is a compile error, not a blank swatch in game.
					Options = namedArray("Options").Select(delegate(string o)
					{
						LinearColour(o, at);
						return o;
					}).ToArray()
				};
				break;
			}
			case "WidgetAttribute":
				item = new ModSettingData
				{
					Type = ModSettingType.Widget,
					Id = id(0),
					Description = description,
					WidgetClass = WidgetClass(mod, a.ConstructorArguments[1].Value as INamedTypeSymbol, at)
				};
				break;
			default:
			{
				string name = attributeClass.Name;
				int length = "Attribute".Length;
				throw new CompileError("unknown setting [ModSetting." + name.Substring(0, name.Length - length) + "]", at);
			}
			}
			// What every entry can have (Blueprint Loader 2.4): shown only while another setting has some values, a step
			// in from the left, in a column beside other settings.
			if (item.Type != ModSettingType.SideEnd)
			{
				item.Indent = named("Indent", fallback: false);
				item.ShowIf = named<string>("ShowIf", null);
				item.ShowIfValues = namedArray("ShowIfValues");
				item.Side = named<string>("Side", null);
				item.SideWidth = named("SideWidth", 0.0);
				if (item.Side != null && !item.Side.Equals("Left", StringComparison.OrdinalIgnoreCase) && !item.Side.Equals("Right", StringComparison.OrdinalIgnoreCase))
				{
					throw new CompileError("Side is \"Left\" or \"Right\"", at);
				}
				if (item.SideWidth < 0.0)
				{
					throw new CompileError("SideWidth is a fraction of the page (up to 1) or pixels, not below 0", at);
				}
			}
			if (item.Type == ModSettingType.Select)
			{
				item.OptionShowIf = namedArray("OptionShowIf");
				item.OptionShowIfValues = namedArray("OptionShowIfValues");
				if (item.OptionShowIf.Count > item.Options.Count || item.OptionShowIfValues.Count > item.Options.Count)
				{
					throw new CompileError("select \"" + item.Id + "\": OptionShowIf and OptionShowIfValues have one entry per option, at most", at);
				}
			}
			shown.Add((item, at));
			list2.Add(item);
			string arg(int i)
			{
				return (a.ConstructorArguments[i].Value as string) ?? "";
			}
			string id(int i)
			{
				string text2 = arg(i);
				if (text2.Length == 0)
				{
					throw new CompileError("a setting id can't be empty", at);
				}
				if (!ids.Add(text2))
				{
					throw new CompileError("two settings have the id \"" + text2 + "\": ids must be unique within the mod", at);
				}
				return text2;
			}
			T named<T>(string name2, T fallback)
			{
				return Named(a, name2, fallback);
			}
			string[] namedArray(string text2)
			{
				TypedConstant value = a.NamedArguments.FirstOrDefault<KeyValuePair<string, TypedConstant>>((KeyValuePair<string, TypedConstant> n) => n.Key == text2).Value;
				if (value.Kind != TypedConstantKind.Array || value.IsNull)
				{
					return Array.Empty<string>();
				}
				return value.Values.Select((TypedConstant v) => (v.Value as string) ?? "").ToArray();
			}
		}
		foreach (var (setting, at2) in shown)
		{
			if (setting.ShowIf != null && !ids.Contains(setting.ShowIf))
			{
				throw new CompileError("ShowIf names a setting id this mod doesn't have: \"" + setting.ShowIf + "\"", at2);
			}
			foreach (string option in setting.OptionShowIf)
			{
				if (option.Length > 0 && !ids.Contains(option))
				{
					throw new CompileError("OptionShowIf names a setting id this mod doesn't have: \"" + option + "\"", at2);
				}
			}
		}
		foreach (var (a2, at3) in translated)
		{
			ReadTranslation(a2, at3, list, translations);
		}
		return list;
	}

	/// <summary>
	/// [ModSetting.Translation("de", ...)]: the mod's name and description in a language (no Id), or a setting's texts (its
	/// Id; a heading's or text's own label, as they have none).
	/// </summary>
	private static void ReadTranslation(AttributeData a, Location? at, List<ModSettingData> settings, List<ModTranslationData> translations)
	{
		string language = ((a.ConstructorArguments[0].Value as string) ?? "").Trim();
		if (language.Length == 0)
		{
			throw new CompileError("a translation needs its language, e.g. \"de\" or \"pt-BR\"", at);
		}
		ModTranslationData translation = translations.FirstOrDefault((ModTranslationData t) => t.Language.Equals(language, StringComparison.OrdinalIgnoreCase));
		if (translation == null)
		{
			translation = new ModTranslationData
			{
				Language = language
			};
			translations.Add(translation);
		}
		string id = Named<string>(a, "Id", null);
		string description = Named<string>(a, "Description", null);
		if (id == null)
		{
			translation.ModName = Named(a, "ModName", translation.ModName);
			translation.Description = description ?? translation.Description;
			return;
		}
		ModSettingData setting = settings.FirstOrDefault((ModSettingData s) => s.Id == id) ?? settings.FirstOrDefault((ModSettingData s) => s.Id == null && s.Label == id);
		if (setting == null)
		{
			throw new CompileError("translation of \"" + id + "\": no setting has that id (or, for a heading or text, that label)", at);
		}
		TypedConstant value = a.NamedArguments.FirstOrDefault<KeyValuePair<string, TypedConstant>>((KeyValuePair<string, TypedConstant> n) => n.Key == "Options").Value;
		string[] options = (value.Kind == TypedConstantKind.Array && !value.IsNull) ? value.Values.Select((TypedConstant v) => (v.Value as string) ?? "").ToArray() : Array.Empty<string>();
		if (options.Length != 0 && options.Length != setting.Options.Count)
		{
			throw new CompileError($"translation of \"{id}\": Options has {options.Length} entries, the setting has {setting.Options.Count}", at);
		}
		translation.Settings.Add(new SettingTranslationData
		{
			Id = id,
			Label = Named<string>(a, "Label", null),
			Description = description,
			Options = options,
			ButtonText = Named<string>(a, "ButtonText", null),
			Placeholder = Named<string>(a, "Placeholder", null)
		});
	}

	private static T Named<T>(AttributeData a, string name, T fallback)
	{
		TypedConstant value = a.NamedArguments.FirstOrDefault<KeyValuePair<string, TypedConstant>>((KeyValuePair<string, TypedConstant> n) => n.Key == name).Value;
		if (!value.IsNull)
		{
			object value2 = value.Value;
			if (value2 is T)
			{
				return (T)value2;
			}
		}
		return fallback;
	}

	private static ModSettingData Slider(AttributeData a, string id, string label, string? description, Location? at)
	{
		double num = Named(a, "Min", 0.0);
		double num2 = Named(a, "Max", 1.0);
		double num3 = Named(a, "Default", 0.0);
		if (num2 <= num)
		{
			throw new CompileError("slider \"" + id + "\": Max must be greater than Min", at);
		}
		if (num3 < num || num3 > num2)
		{
			throw new CompileError("slider \"" + id + "\": Default must be between Min and Max", at);
		}
		return new ModSettingData
		{
			Type = ModSettingType.Slider,
			Id = id,
			Label = label,
			Description = description,
			DefaultValue = num3,
			Min = num,
			Max = num2,
			Step = Named(a, "Step", 0.0),
			ValueWidth = Named(a, "ValueWidth", 0.0),
			Percentage = Named(a, "Percentage", fallback: false)
		};
	}

	private static ModSettingData Select(string id, string label, string? description, string[] options, int selected, Location? at)
	{
		if (options.Length == 0)
		{
			throw new CompileError("select \"" + id + "\" needs at least one option", at);
		}
		if (selected < 0 || selected >= options.Length)
		{
			throw new CompileError($"select \"{id}\": Default is an option index, from 0 to {options.Length - 1}", at);
		}
		return new ModSettingData
		{
			Type = ModSettingType.Select,
			Id = id,
			Label = label,
			Description = description,
			Options = options,
			DefaultOption = selected
		};
	}

	private static string WidgetClass(ModCompiler mod, INamedTypeSymbol? type, Location? at)
	{
		if (type == null || !Symbols.IsSource(type) || type.IsAbstract || !mod.IsSubclass(Symbols.ClassPathAttr(mod.Symbols.NativeBase(type)) ?? "", "/Script/UMG.UserWidget"))
		{
			throw new CompileError("[ModSetting.Widget] needs a widget class of your mod (a class deriving from UUserWidget)", at);
		}
		return $"{mod.Symbols.ModRoot}/{type.Name}.{type.Name}_C";
	}

	public static (float, float, float, float) LinearColour(string hex, Location? at)
	{
		string text = hex.TrimStart('#');
		int length = text.Length;
		bool flag = ((length == 6 || length == 8) ? true : false);
		if (!flag || !uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var result))
		{
			throw new CompileError("\"" + hex + "\" is not a hex colour: use \"#RRGGBB\", e.g. \"#FF8800\"", at);
		}
		if (text.Length == 6)
		{
			result = (result << 8) | 0xFF;
		}
		return (linear(result >> 24), linear((result >> 16) & 0xFF), linear((result >> 8) & 0xFF), (float)(result & 0xFF) / 255f);
		static float linear(uint c)
		{
			double num = (double)c / 255.0;
			return (float)((num <= 0.04045) ? (num / 12.92) : Math.Pow((num + 0.055) / 1.055, 2.4));
		}
	}
}
