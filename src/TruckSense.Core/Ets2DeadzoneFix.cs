using System.Globalization;
using System.Text.RegularExpressions;

namespace TruckSense.Core;

public sealed record DeadzoneChange(string Constant, string Control, string StickAxis, double Before, double After);
public sealed record DeadzonePatch(string Original, string Updated, IReadOnlyList<DeadzoneChange> Changes);

/// <summary>Changes only verified stock-axis deadzone constants, never input bindings or mix expressions.</summary>
public static class Ets2DeadzoneFix
{
    public static DeadzonePatch Prepare(string contents, DriftReport report)
    {
        if (!report.CanApply) throw new InvalidDataException("Messung nicht zuverlässig. Controller unberührt erneut testen.");
        if (!contents.TrimStart('\uFEFF', ' ', '\r', '\n').StartsWith("SiiNunit", StringComparison.Ordinal))
            throw new InvalidDataException("Keine lesbare controls.sii. Verschlüsselte Dateien werden nicht verändert.");
        var aliases = new[] { ("j_steer", "c_steer_dz", "Lenkung"), ("j_look_lr", "c_lr_dz", "Kamera horizontal"), ("j_look_ud", "c_ud_dz", "Kamera vertikal") };
        var changes = new List<DeadzoneChange>();
        var devices = new HashSet<string>();
        var updated = contents;
        foreach (var (alias, constant, label) in aliases)
        {
            var matches = Regex.Matches(contents, @"input\s+" + alias + @"\s+`(?<device>joy\d*)\.(?<axis>x|y|rx|ry)`", RegexOptions.CultureInvariant);
            var allAliases = Regex.Matches(contents, @"input\s+" + alias + @"\s+`[^`]*`", RegexOptions.CultureInvariant);
            if (matches.Count != 1 || allAliases.Count != 1) throw new InvalidDataException($"{label}: keine eindeutige Standard-Stickachse. Belegung manuell prüfen.");
            var axis = matches[0].Groups["axis"].Value;
            devices.Add(matches[0].Groups["device"].Value);
            var value = axis switch { "x" => report.Left.DeadzoneX, "y" => report.Left.DeadzoneY, "rx" => report.Right.DeadzoneX, "ry" => report.Right.DeadzoneY, _ => throw new InvalidDataException() };
            var constants = Regex.Matches(contents, @"(?<prefix>constant\s+" + constant + @"\s+)(?<value>[0-9]+(?:\.[0-9]+)?)(?=[\s""\\])", RegexOptions.CultureInvariant);
            if (constants.Count != 1 || Regex.Matches(contents, @"constant\s+" + constant + @"\s+", RegexOptions.CultureInvariant).Count != 1) throw new InvalidDataException($"{constant}: fehlt oder ist mehrdeutig. Datei bleibt unverändert.");
            var before = double.Parse(constants[0].Groups["value"].Value, CultureInfo.InvariantCulture);
            if (before is < 0 or > 1) throw new InvalidDataException("Ungültige bestehende Totzone.");
            var expression = new Regex(@"(?<prefix>constant\s+" + constant + @"\s+)[0-9]+(?:\.[0-9]+)?(?=[\s""\\])", RegexOptions.CultureInvariant);
            updated = expression.Replace(updated, m => m.Groups["prefix"].Value + value.ToString("0.000000", CultureInfo.InvariantCulture), 1);
            var name = axis switch { "x" => "Links X", "y" => "Links Y", "rx" => "Rechts X", _ => "Rechts Y" };
            changes.Add(new(constant, label, name, before, value));
        }
        if (devices.Count != 1) throw new InvalidDataException("Lenkung und Kamera verwenden verschiedene Geräte. Für diese Belegung ist keine automatische Korrektur möglich.");
        return new(contents, updated, changes);
    }
    public static string Apply(string file, DeadzonePatch patch, Func<bool> gameRunning)
    {
        if (gameRunning()) throw new IOException("ETS2 zuerst beenden. Im laufenden Spiel wird keine Datei geändert.");
        if (!Path.GetFileName(file).Equals("controls.sii", StringComparison.OrdinalIgnoreCase)) throw new IOException("Bitte eine controls.sii auswählen.");
        var current = File.ReadAllText(file);
        if (current != patch.Original) throw new IOException("Die Datei wurde seit der Vorschau geändert. Bitte neu auswählen.");
        if (patch.Original == patch.Updated) throw new IOException("Die passenden Totzonen sind bereits eingetragen.");
        // Keep the original byte format/BOM and the complete original as a restorable backup.
        var originalBytes = File.ReadAllBytes(file);
        var hasBom = originalBytes.Length >= 3 && originalBytes[0] == 0xef && originalBytes[1] == 0xbb && originalBytes[2] == 0xbf;
        if (!new System.Text.UTF8Encoding(false, true).GetString(hasBom ? originalBytes.AsSpan(3) : originalBytes).Equals(current, StringComparison.Ordinal))
            throw new IOException("Unbekannte Textkodierung. Datei bleibt unverändert.");
        var backup = file + ".trucksense-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture) + ".bak";
        var temporary = file + ".trucksense-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, patch.Updated, new System.Text.UTF8Encoding(hasBom));
            if (gameRunning() || !File.ReadAllBytes(file).SequenceEqual(originalBytes)) throw new IOException("ETS2 gestartet oder Datei verändert. Nichts übernommen.");
            File.Replace(temporary, file, backup);
            return backup;
        }
        finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    public static void Restore(string file, string backup, DeadzonePatch patch, Func<bool> gameRunning)
    {
        if (gameRunning()) throw new IOException("ETS2 zuerst beenden.");
        if (File.ReadAllText(file) != patch.Updated) throw new IOException("Profil wurde danach verändert. Automatisches Rückgängigmachen abgelehnt; Backup ist weiterhin vorhanden.");
        if (File.ReadAllText(backup) != patch.Original) throw new IOException("Backup verändert. Keine automatische Wiederherstellung.");
        var original = File.ReadAllBytes(backup);
        var temporary = file + ".trucksense-restore-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, original);
            if (gameRunning() || File.ReadAllText(file) != patch.Updated || !File.ReadAllBytes(backup).SequenceEqual(original)) throw new IOException("Spiel oder Profilstatus geändert. Nichts wiederhergestellt.");
            File.Replace(temporary, file, null);
        }
        finally { try { if (File.Exists(temporary)) File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
