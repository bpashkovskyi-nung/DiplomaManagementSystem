namespace DiplomaManagementSystem.Domain;

public static class EmployeeWorkloadLimitMessages
{
    public const string SupervisorLimitReached =
        "Ліміт студентів-керівника для цієї групи вичерпано.";

    public const string ReviewerLimitReached =
        "Ліміт студентів-рецензента для цієї групи вичерпано.";

    public const string ReviewerLimitNotSet =
        "Для цього викладача в групі студента не задано ліміт рецензента на сесії.";

    public const string SupervisorNotAvailableForStudent =
        "Цього викладача не можна обрати керівником: ліміт вичерпано або не задано.";

    public const string StudentStudyGroupRequired =
        "У студента не задано навчальну групу; перевірка ліміту неможлива.";

    public const string SupervisorAutoRejectedDueToLimit =
        "Автоматично відхилено: ліміт місць керівника для вашої групи вичерпано.";
}
