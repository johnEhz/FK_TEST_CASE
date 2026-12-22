using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfUserStore(AppDbContext db) : IUserStore
{
    public async Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct) =>
        ToRecord(await db.Users.AsNoTracking().Include(u => u.Roles).Where(u => u.Email == email).FirstOrDefaultAsync(ct));

    public async Task<UserRecord?> FindByIdAsync(string userId, CancellationToken ct) =>
        ToRecord(await db.Users.AsNoTracking().Include(u => u.Roles).Where(u => u.Id == userId).FirstOrDefaultAsync(ct));

    public async Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct) =>
        (await db.Users.AsNoTracking().Include(u => u.Roles).OrderBy(u => u.Email).ToListAsync(ct)).Select(ToRecord).OfType<UserRecord>().ToList();

    private static UserRecord? ToRecord(UserEntity? u) => u is null
        ? null
        : new UserRecord(u.Id, u.Email, u.DisplayName, u.PasswordHash,
            Roles.All.Where(r => u.Roles.Any(x => x.Role == r)).ToList(), u.SupplierId);
}