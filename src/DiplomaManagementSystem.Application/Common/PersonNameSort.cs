namespace DiplomaManagementSystem.Application.Common;

public static class PersonNameSort
{
    /// <summary>
    /// Прізвище для сортування: перше слово ПІБ («Прізвище Ім'я По батькові»).
    /// </summary>
    public static string SurnameKey(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return string.Empty;
        }

        string[] parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[0] : fullName.Trim();
    }

    public static int CompareBySurname(string? left, string? right)
    {
        int surnameCompare = string.Compare(
            SurnameKey(left),
            SurnameKey(right),
            StringComparison.CurrentCultureIgnoreCase);

        if (surnameCompare != 0)
        {
            return surnameCompare;
        }

        return string.Compare(left, right, StringComparison.CurrentCultureIgnoreCase);
    }
}
