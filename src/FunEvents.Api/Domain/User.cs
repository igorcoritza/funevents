namespace FunEvents.Api.Domain;

public class User
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
}
