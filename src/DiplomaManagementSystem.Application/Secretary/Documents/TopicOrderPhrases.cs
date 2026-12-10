using DiplomaManagementSystem.Domain.Enums;

namespace DiplomaManagementSystem.Application.Secretary.Documents;

internal static class TopicOrderPhrases
{
    public static string FormatSessionLevelPhrase(DefenceSessionType sessionType) => sessionType switch
    {
        DefenceSessionType.Bachelor => "першого бакалаврського рівня вищої освіти",
        DefenceSessionType.Master => "другого магістерського рівня вищої освіти",
        _ => string.Empty,
    };

    public static string FormatWorkPhrase(DefenceSessionType sessionType) => sessionType switch
    {
        DefenceSessionType.Master => "магістерських робіт",
        _ => "бакалаврських робіт",
    };

    public static string FormatRegulationSentence(DefenceSessionType sessionType, string universityLocative)
    {
        string preparation = sessionType == DefenceSessionType.Master
            ? "магістрів"
            : "бакалаврів";
        return $"Згідно «Положення про підготовку {preparation} в {universityLocative}»,";
    }

    public static string FormatGroupsClause(IReadOnlyList<string> groupNames)
    {
        string names = string.Join(", ", groupNames);
        return groupNames.Count <= 1
            ? $"групи {names}"
            : $"груп {names}";
    }

}
