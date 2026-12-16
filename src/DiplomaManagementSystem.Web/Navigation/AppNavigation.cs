using Microsoft.AspNetCore.Mvc.Rendering;

namespace DiplomaManagementSystem.Web.Navigation;

public static class AppNavigation
{
    public static bool IsCurrent(ViewContext context, string area, string controller, string action)
    {
        RouteValueDictionary values = context.RouteData.Values;
        return string.Equals(values["area"]?.ToString() ?? string.Empty, area, StringComparison.OrdinalIgnoreCase)
               && string.Equals(values["controller"]?.ToString(), controller, StringComparison.OrdinalIgnoreCase)
               && string.Equals(values["action"]?.ToString(), action, StringComparison.OrdinalIgnoreCase);
    }

    public static string? CurrentLocation(ViewContext context, string area, string controller, string action)
    {
        if (IsCurrent(context, area, controller, action))
        {
            return "page";
        }

        RouteValueDictionary values = context.RouteData.Values;
        if (!string.Equals(values["area"]?.ToString(), area, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? currentController = values["controller"]?.ToString();
        bool sameController = string.Equals(currentController, controller, StringComparison.OrdinalIgnoreCase);
        bool homeSection = controller == "Home" && (area switch
        {
            "Admin" => currentController != "ActivityLog",
            "Employee" => currentController is not ("Diplomas" or "Reports"),
            "SuperAdmin" => true,
            _ => false,
        });

        bool nestedAction = sameController && (action == "Index" || values["action"]?.ToString() == "Details");
        return nestedAction || homeSection ? "location" : null;
    }

    public static string? AreaLabel(string? area) => area switch
    {
        "Admin" => "Адміністрування кафедри",
        "SuperAdmin" => "Управління системою",
        "Employee" => "Кабінет викладача",
        "Secretary" => "Кабінет секретаря",
        "Student" => "Кабінет студента",
        _ => null,
    };
}
