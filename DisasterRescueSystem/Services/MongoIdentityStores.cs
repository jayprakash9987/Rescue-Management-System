using System.Security.Claims;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DisasterRescueSystem.Services;

public sealed class MongoUserStore :
    IUserStore<ApplicationUser>,
    IUserPasswordStore<ApplicationUser>,
    IUserEmailStore<ApplicationUser>,
    IUserSecurityStampStore<ApplicationUser>,
    IUserLockoutStore<ApplicationUser>,
    IUserPhoneNumberStore<ApplicationUser>,
    IUserTwoFactorStore<ApplicationUser>,
    IUserLoginStore<ApplicationUser>,
    IUserRoleStore<ApplicationUser>,
    IUserClaimStore<ApplicationUser>
{
    private readonly IMongoCollection<ApplicationUser> _users;
    private readonly IMongoCollection<ApplicationRole> _roles;
    private readonly IdentityErrorDescriber _errors;

    public MongoUserStore(IMongoDatabase database, IdentityErrorDescriber errors)
    {
        _users = database.GetCollection<ApplicationUser>("AspNetUsers");
        _roles = database.GetCollection<ApplicationRole>("AspNetRoles");
        _errors = errors;
        var index = new CreateIndexModel<ApplicationUser>(
            Builders<ApplicationUser>.IndexKeys.Ascending(user => user.NormalizedUserName),
            new CreateIndexOptions { Unique = true, Name = "UX_AspNetUsers_NormalizedUserName" });
        _users.Indexes.CreateOne(index);
        var emailIndex = new CreateIndexModel<ApplicationUser>(
            Builders<ApplicationUser>.IndexKeys.Ascending(user => user.NormalizedEmail),
            new CreateIndexOptions { Unique = true, Name = "UX_AspNetUsers_NormalizedEmail" });
        _users.Indexes.CreateOne(emailIndex);
        var firebaseUidIndex = new CreateIndexModel<ApplicationUser>(
            Builders<ApplicationUser>.IndexKeys.Ascending(user => user.FirebaseUid),
            new CreateIndexOptions<ApplicationUser>
            {
                Unique = true,
                Name = "UX_AspNetUsers_FirebaseUid",
                PartialFilterExpression = Builders<ApplicationUser>.Filter.Type(user => user.FirebaseUid, BsonType.String)
            });
        _users.Indexes.CreateOne(firebaseUidIndex);
    }

    public async Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        try
        {
            await _users.InsertOneAsync(user, cancellationToken: cancellationToken);
            return IdentityResult.Success;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return IdentityResult.Failed(_errors.DuplicateUserName(user.UserName ?? user.Id));
        }
    }

    public async Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        var result = await _users.ReplaceOneAsync(
            item => item.Id == user.Id,
            user,
            cancellationToken: cancellationToken);
        return result.MatchedCount == 1
            ? IdentityResult.Success
            : IdentityResult.Failed(_errors.ConcurrencyFailure());
    }

    public async Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var result = await _users.DeleteOneAsync(item => item.Id == user.Id, cancellationToken);
        return result.DeletedCount == 1
            ? IdentityResult.Success
            : IdentityResult.Failed(_errors.ConcurrencyFailure());
    }

    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Id);

    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.UserName);

    public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
    {
        user.UserName = userName;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.NormalizedUserName);

    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
    {
        user.NormalizedUserName = normalizedName;
        return Task.CompletedTask;
    }

    public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
        _users.Find(user => user.Id == userId).FirstOrDefaultAsync(cancellationToken);

    public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
        _users.Find(user => user.NormalizedUserName == normalizedUserName).FirstOrDefaultAsync(cancellationToken);

    public Task SetPasswordHashAsync(ApplicationUser user, string? passwordHash, CancellationToken cancellationToken)
    {
        user.PasswordHash = passwordHash;
        return Task.CompletedTask;
    }

    public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PasswordHash);

    public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PasswordHash is not null);

    public Task SetEmailAsync(ApplicationUser user, string? email, CancellationToken cancellationToken)
    {
        user.Email = email;
        return Task.CompletedTask;
    }

    public Task<string?> GetEmailAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.Email);

    public Task<bool> GetEmailConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.EmailConfirmed);

    public Task SetEmailConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken)
    {
        user.EmailConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public Task<ApplicationUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        _users.Find(user => user.NormalizedEmail == normalizedEmail).FirstOrDefaultAsync(cancellationToken);

    public Task<string?> GetNormalizedEmailAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.NormalizedEmail);

    public Task SetNormalizedEmailAsync(ApplicationUser user, string? normalizedEmail, CancellationToken cancellationToken)
    {
        user.NormalizedEmail = normalizedEmail;
        return Task.CompletedTask;
    }

    public Task SetSecurityStampAsync(ApplicationUser user, string stamp, CancellationToken cancellationToken)
    {
        user.SecurityStamp = stamp;
        return Task.CompletedTask;
    }

    public Task<string?> GetSecurityStampAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.SecurityStamp);

    public Task<int> GetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.AccessFailedCount);

    public Task<int> IncrementAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        user.AccessFailedCount++;
        return Task.FromResult(user.AccessFailedCount);
    }

    public Task ResetAccessFailedCountAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        user.AccessFailedCount = 0;
        return Task.CompletedTask;
    }

    public Task SetAccessFailedCountAsync(ApplicationUser user, int count, CancellationToken cancellationToken)
    {
        user.AccessFailedCount = count;
        return Task.CompletedTask;
    }

    public Task<bool> GetLockoutEnabledAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.LockoutEnabled);

    public Task SetLockoutEnabledAsync(ApplicationUser user, bool enabled, CancellationToken cancellationToken)
    {
        user.LockoutEnabled = enabled;
        return Task.CompletedTask;
    }

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.LockoutEnd);

    public Task SetLockoutEndDateAsync(ApplicationUser user, DateTimeOffset? lockoutEnd, CancellationToken cancellationToken)
    {
        user.LockoutEnd = lockoutEnd;
        return Task.CompletedTask;
    }

    public Task SetPhoneNumberAsync(ApplicationUser user, string? phoneNumber, CancellationToken cancellationToken)
    {
        user.PhoneNumber = phoneNumber;
        return Task.CompletedTask;
    }

    public Task<string?> GetPhoneNumberAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PhoneNumber);

    public Task<bool> GetPhoneNumberConfirmedAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.PhoneNumberConfirmed);

    public Task SetPhoneNumberConfirmedAsync(ApplicationUser user, bool confirmed, CancellationToken cancellationToken)
    {
        user.PhoneNumberConfirmed = confirmed;
        return Task.CompletedTask;
    }

    public Task SetTwoFactorEnabledAsync(ApplicationUser user, bool enabled, CancellationToken cancellationToken)
    {
        user.TwoFactorEnabled = enabled;
        return Task.CompletedTask;
    }

    public Task<bool> GetTwoFactorEnabledAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult(user.TwoFactorEnabled);

    public async Task AddLoginAsync(ApplicationUser user, UserLoginInfo login, CancellationToken cancellationToken)
    {
        user.ExternalLogins.RemoveAll(existing =>
            existing.LoginProvider == login.LoginProvider && existing.ProviderKey == login.ProviderKey);
        user.ExternalLogins.Add(new MongoExternalLogin
        {
            LoginProvider = login.LoginProvider,
            ProviderKey = login.ProviderKey,
            ProviderDisplayName = login.ProviderDisplayName
        });
        await UpdateAsync(user, cancellationToken);
    }

    public async Task RemoveLoginAsync(ApplicationUser user, string loginProvider, string providerKey, CancellationToken cancellationToken)
    {
        user.ExternalLogins.RemoveAll(login =>
            login.LoginProvider == loginProvider && login.ProviderKey == providerKey);
        await UpdateAsync(user, cancellationToken);
    }

    public Task<IList<UserLoginInfo>> GetLoginsAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult<IList<UserLoginInfo>>(user.ExternalLogins
            .Select(login => new UserLoginInfo(login.LoginProvider, login.ProviderKey, login.ProviderDisplayName))
            .ToList());

    public Task<ApplicationUser?> FindByLoginAsync(string loginProvider, string providerKey, CancellationToken cancellationToken) =>
        _users.Find(user => user.ExternalLogins.Any(login =>
            login.LoginProvider == loginProvider && login.ProviderKey == providerKey))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddToRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await _roles.Find(item => item.NormalizedName == normalizedRoleName)
            .FirstOrDefaultAsync(cancellationToken);
        if (role is not null && !user.RoleIds.Contains(role.Id, StringComparer.Ordinal))
        {
            user.RoleIds.Add(role.Id);
            await UpdateAsync(user, cancellationToken);
        }
    }

    public async Task RemoveFromRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await _roles.Find(item => item.NormalizedName == normalizedRoleName)
            .FirstOrDefaultAsync(cancellationToken);
        if (role is not null && user.RoleIds.Remove(role.Id))
            await UpdateAsync(user, cancellationToken);
    }

    public async Task<IList<string>> GetRolesAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var roles = await _roles.Find(role => user.RoleIds.Contains(role.Id)).ToListAsync(cancellationToken);
        return roles.Where(role => role.Name is not null).Select(role => role.Name!).ToList();
    }

    public async Task<bool> IsInRoleAsync(ApplicationUser user, string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await _roles.Find(item => item.NormalizedName == normalizedRoleName)
            .FirstOrDefaultAsync(cancellationToken);
        return role is not null && user.RoleIds.Contains(role.Id, StringComparer.Ordinal);
    }

    public async Task<IList<ApplicationUser>> GetUsersInRoleAsync(string normalizedRoleName, CancellationToken cancellationToken)
    {
        var role = await _roles.Find(item => item.NormalizedName == normalizedRoleName)
            .FirstOrDefaultAsync(cancellationToken);
        return role is null
            ? []
            : await _users.Find(user => user.RoleIds.Contains(role.Id)).ToListAsync(cancellationToken);
    }

    public Task<IList<Claim>> GetClaimsAsync(ApplicationUser user, CancellationToken cancellationToken) =>
        Task.FromResult<IList<Claim>>(user.Claims.Select(ToClaim).ToList());

    public async Task AddClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        user.Claims.AddRange(claims.Select(FromClaim));
        await UpdateAsync(user, cancellationToken);
    }

    public async Task ReplaceClaimAsync(ApplicationUser user, Claim claim, Claim newClaim, CancellationToken cancellationToken)
    {
        user.Claims = user.Claims.Select(existing =>
            existing.Type == claim.Type && existing.Value == claim.Value ? FromClaim(newClaim) : existing).ToList();
        await UpdateAsync(user, cancellationToken);
    }

    public async Task RemoveClaimsAsync(ApplicationUser user, IEnumerable<Claim> claims, CancellationToken cancellationToken)
    {
        var removals = claims.Select(claim => (claim.Type, claim.Value)).ToHashSet();
        user.Claims.RemoveAll(claim => removals.Contains((claim.Type, claim.Value)));
        await UpdateAsync(user, cancellationToken);
    }

    public async Task<IList<ApplicationUser>> GetUsersForClaimAsync(Claim claim, CancellationToken cancellationToken) =>
        await _users.Find(user => user.Claims.Any(item => item.Type == claim.Type && item.Value == claim.Value))
            .ToListAsync(cancellationToken);

    private static MongoIdentityClaim FromClaim(Claim claim) => new()
    {
        Type = claim.Type,
        Value = claim.Value,
        ValueType = claim.ValueType,
        Issuer = claim.Issuer,
        OriginalIssuer = claim.OriginalIssuer
    };

    private static Claim ToClaim(MongoIdentityClaim claim) =>
        new(claim.Type, claim.Value, claim.ValueType, claim.Issuer, claim.OriginalIssuer);

    public void Dispose() { }
}

public sealed class MongoRoleStore : IRoleStore<ApplicationRole>, IRoleClaimStore<ApplicationRole>
{
    private readonly IMongoCollection<ApplicationRole> _roles;
    private readonly IdentityErrorDescriber _errors;

    public MongoRoleStore(IMongoDatabase database, IdentityErrorDescriber errors)
    {
        _roles = database.GetCollection<ApplicationRole>("AspNetRoles");
        _errors = errors;
        var index = new CreateIndexModel<ApplicationRole>(
            Builders<ApplicationRole>.IndexKeys.Ascending(role => role.NormalizedName),
            new CreateIndexOptions { Unique = true, Name = "UX_AspNetRoles_NormalizedName" });
        _roles.Indexes.CreateOne(index);
    }

    public async Task<IdentityResult> CreateAsync(ApplicationRole role, CancellationToken cancellationToken)
    {
        try
        {
            await _roles.InsertOneAsync(role, cancellationToken: cancellationToken);
            return IdentityResult.Success;
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            return IdentityResult.Failed(_errors.DuplicateRoleName(role.Name ?? role.Id));
        }
    }

    public async Task<IdentityResult> UpdateAsync(ApplicationRole role, CancellationToken cancellationToken)
    {
        role.ConcurrencyStamp = Guid.NewGuid().ToString();
        var result = await _roles.ReplaceOneAsync(item => item.Id == role.Id, role, cancellationToken: cancellationToken);
        return result.MatchedCount == 1
            ? IdentityResult.Success
            : IdentityResult.Failed(_errors.ConcurrencyFailure());
    }

    public async Task<IdentityResult> DeleteAsync(ApplicationRole role, CancellationToken cancellationToken)
    {
        var result = await _roles.DeleteOneAsync(item => item.Id == role.Id, cancellationToken);
        return result.DeletedCount == 1
            ? IdentityResult.Success
            : IdentityResult.Failed(_errors.ConcurrencyFailure());
    }

    public Task<string> GetRoleIdAsync(ApplicationRole role, CancellationToken cancellationToken) =>
        Task.FromResult(role.Id);

    public Task<string?> GetRoleNameAsync(ApplicationRole role, CancellationToken cancellationToken) =>
        Task.FromResult(role.Name);

    public Task SetRoleNameAsync(ApplicationRole role, string? roleName, CancellationToken cancellationToken)
    {
        role.Name = roleName;
        return Task.CompletedTask;
    }

    public Task<string?> GetNormalizedRoleNameAsync(ApplicationRole role, CancellationToken cancellationToken) =>
        Task.FromResult(role.NormalizedName);

    public Task SetNormalizedRoleNameAsync(ApplicationRole role, string? normalizedName, CancellationToken cancellationToken)
    {
        role.NormalizedName = normalizedName;
        return Task.CompletedTask;
    }

    public Task<ApplicationRole?> FindByIdAsync(string roleId, CancellationToken cancellationToken) =>
        _roles.Find(role => role.Id == roleId).FirstOrDefaultAsync(cancellationToken);

    public Task<ApplicationRole?> FindByNameAsync(string normalizedRoleName, CancellationToken cancellationToken) =>
        _roles.Find(role => role.NormalizedName == normalizedRoleName).FirstOrDefaultAsync(cancellationToken);

    public Task<IList<Claim>> GetClaimsAsync(ApplicationRole role, CancellationToken cancellationToken) =>
        Task.FromResult<IList<Claim>>(role.Claims.Select(claim =>
            new Claim(claim.Type, claim.Value, claim.ValueType, claim.Issuer, claim.OriginalIssuer)).ToList());

    public async Task AddClaimAsync(ApplicationRole role, Claim claim, CancellationToken cancellationToken)
    {
        role.Claims.Add(new MongoIdentityClaim
        {
            Type = claim.Type,
            Value = claim.Value,
            ValueType = claim.ValueType,
            Issuer = claim.Issuer,
            OriginalIssuer = claim.OriginalIssuer
        });
        await UpdateAsync(role, cancellationToken);
    }

    public async Task RemoveClaimAsync(ApplicationRole role, Claim claim, CancellationToken cancellationToken)
    {
        role.Claims.RemoveAll(existing => existing.Type == claim.Type && existing.Value == claim.Value);
        await UpdateAsync(role, cancellationToken);
    }

    public void Dispose() { }
}
