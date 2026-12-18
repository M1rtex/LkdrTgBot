using System.ComponentModel.DataAnnotations;
namespace Application.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    
    [Required] public string ConnectionString { get; init; } = "Data Source=lkdr.db";
    
    public bool ApplyMigrations { get; init; } = true;
}