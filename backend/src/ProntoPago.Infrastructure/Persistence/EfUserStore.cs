using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfUserStore(AppDbContext db) : IUserStore
{
    public async Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => new UserRecord(u.Id, u.Email, u.PasswordHash, u.Role, u.SupplierId))
            .FirstOrDefaultAsync(ct);
}
