using System;
using System.Collections.Generic;

namespace NeoRuneExtended.Assets;

public sealed class ModInfoData
{
	public required string ModName { get; init; }

	public string? Version { get; init; }

	public string? Author { get; init; }

	public string? AuthorUrl { get; init; }

	public string? Description { get; init; }

	public IReadOnlyList<ModSettingData> Settings { get; init; } = Array.Empty<ModSettingData>();

	/// <summary>The mod's id on Nexus Mods (0 = not there), for the Mods tab's update check.</summary>
	public int NexusModsId { get; init; }

	/// <summary>Its file's name on Nexus Mods, when the page has several (else the main file's version counts).</summary>
	public string? NexusFileName { get; init; }

	public IReadOnlyList<ModTranslationData> Translations { get; init; } = Array.Empty<ModTranslationData>();
}

/// <summary>A mod's text in another language: its name, description and settings (matched by id, or a heading's label).</summary>
public sealed class ModTranslationData
{
	public required string Language { get; init; }

	public string? ModName { get; set; }

	public string? Description { get; set; }

	public List<SettingTranslationData> Settings { get; } = new List<SettingTranslationData>();
}

public sealed class SettingTranslationData
{
	public required string Id { get; init; }

	public string? Label { get; init; }

	public string? Description { get; init; }

	public IReadOnlyList<string> Options { get; init; } = Array.Empty<string>();

	public string? ButtonText { get; init; }

	public string? Placeholder { get; init; }
}
