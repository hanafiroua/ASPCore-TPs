internal static class ValidationTrace
{
    public static void Scenario(string output, int number, string name, string expected, string observed, bool success)
    {
        var text = $"Scénario {number:00} — {name}\nAttendu : {expected}\nObservé : {observed}\n" +
            $"Statut : {(success ? "réussi" : "échoué")}\n";
        File.WriteAllText(Path.Combine(output, $"{number:00}-scenario.txt"), text);
        Require(success, $"Scénario {number:00} — {observed}");
    }

    public static void Require(bool success, string observation)
    {
        Console.WriteLine($"{(success ? "Réussi" : "Échoué")} | {observation}");
        if (!success)
        {
            throw new InvalidOperationException(observation);
        }
    }
}
