namespace CheckLore.Core.Constants;

public static class StatusConstants
{
    public const string Todo = "todo";
    public const string InProgress = "in_progress";
    public const string Review = "review";
    public const string Done = "done";

    public const string TodoColor = "#6b7280";
    public const string InProgressColor = "#3b82f6";
    public const string ReviewColor = "#f59e0b";
    public const string DoneColor = "#22c55e";

    public static string? GetBaseColor(string? statusId) => statusId switch
    {
        Todo => TodoColor,
        InProgress => InProgressColor,
        "inprogress" => InProgressColor,
        Review => ReviewColor,
        Done => DoneColor,
        _ => null
    };
}
