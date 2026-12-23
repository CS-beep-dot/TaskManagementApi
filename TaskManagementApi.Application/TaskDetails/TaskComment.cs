namespace TaskManagementApi.Application.TaskDetails
{
    public record TaskComment(
            int CommentId,
            string Text,
            string Author,
            DateTimeOffset CreatedAt
        );
}
