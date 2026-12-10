using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace SmartPantry.Localization;

public class LocalizationParity_Tests
{
    [Fact]
    public void Es_And_En_Localization_Files_Should_Have_Exact_Key_Parity_And_Valid_Values()
    {
        var esEntries = ReadLocalizationEntries("es.json");
        var enEntries = ReadLocalizationEntries("en.json");

        esEntries.Count.ShouldBeGreaterThan(0);
        enEntries.Count.ShouldBeGreaterThan(0);

        var esDuplicates = FindDuplicates(esEntries);
        var enDuplicates = FindDuplicates(enEntries);

        esDuplicates.ShouldBeEmpty($"es.json contiene claves duplicadas: {string.Join(", ", esDuplicates)}");
        enDuplicates.ShouldBeEmpty($"en.json contiene claves duplicadas: {string.Join(", ", enDuplicates)}");

        var esKeys = new HashSet<string>(esEntries.Select(e => e.Key), StringComparer.Ordinal);
        var enKeys = new HashSet<string>(enEntries.Select(e => e.Key), StringComparer.Ordinal);

        var onlyInEs = esKeys.Except(enKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var onlyInEn = enKeys.Except(esKeys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal).ToList();

        onlyInEs.ShouldBeEmpty($"Claves presentes solo en es.json: {string.Join(", ", onlyInEs)}");
        onlyInEn.ShouldBeEmpty($"Claves presentes solo en en.json: {string.Join(", ", onlyInEn)}");

        var emptyInEs = esEntries.Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key).ToList();
        var emptyInEn = enEntries.Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key).ToList();

        emptyInEs.ShouldBeEmpty($"es.json contiene valores vacíos para: {string.Join(", ", emptyInEs)}");
        emptyInEn.ShouldBeEmpty($"en.json contiene valores vacíos para: {string.Join(", ", emptyInEn)}");
    }

    private static List<KeyValuePair<string, string?>> ReadLocalizationEntries(string fileName)
    {
        var assembly = typeof(SmartPantryResource).Assembly;
        var resourceName = assembly
            .GetManifestResourceNames()
            .SingleOrDefault(n => n.EndsWith($".Localization.SmartPantry.{fileName}", StringComparison.Ordinal));

        resourceName.ShouldNotBeNull($"No se encontró el recurso embebido de localización '{fileName}'.");

        using var stream = assembly.GetManifestResourceStream(resourceName!);
        stream.ShouldNotBeNull($"No se pudo abrir el stream del recurso '{resourceName}'.");

        using var document = JsonDocument.Parse(stream!);
        document.RootElement.TryGetProperty("Texts", out var textsElement).ShouldBeTrue(
            $"El archivo '{fileName}' debe contener una sección 'Texts'.");
        textsElement.ValueKind.ShouldBe(JsonValueKind.Object);

        var entries = new List<KeyValuePair<string, string?>>();
        foreach (var property in textsElement.EnumerateObject())
        {
            entries.Add(new KeyValuePair<string, string?>(property.Name, property.Value.GetString()));
        }

        return entries;
    }

    private static List<string> FindDuplicates(IEnumerable<KeyValuePair<string, string?>> entries)
    {
        return entries
            .GroupBy(e => e.Key, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();
    }
}
