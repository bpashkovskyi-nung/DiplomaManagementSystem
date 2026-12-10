namespace DiplomaManagementSystem.Application.Secretary.Documents;

internal static class OrderUnitName
{
    public static string ForOrder(string? explicitGenitive, string nominative)
    {
        if (!string.IsNullOrWhiteSpace(explicitGenitive))
        {
            return explicitGenitive.Trim();
        }

        return Decline(nominative);
    }

    private static string Decline(string name)
    {
        string trimmed = name.Trim();
        (string Nominative, string Genitive)[] prefixes =
        [
            ("Факультет ", "факультету "),
            ("факультет ", "факультету "),
            ("Інститут ", "інституту "),
            ("інститут ", "інституту "),
            ("Кафедра ", "кафедри "),
            ("кафедра ", "кафедри "),
        ];

        foreach ((string nominative, string genitive) in prefixes)
        {
            if (trimmed.StartsWith(nominative, StringComparison.Ordinal))
            {
                return genitive + trimmed[nominative.Length..];
            }
        }

        return trimmed;
    }
}
