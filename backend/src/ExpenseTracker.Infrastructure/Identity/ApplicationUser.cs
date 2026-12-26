using Microsoft.AspNetCore.Identity;

namespace ExpenseTracker.Infrastructure.Identity;

// Lives in Infrastructure because it depends on ASP.NET Core Identity; the Domain stays framework-free.
public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
