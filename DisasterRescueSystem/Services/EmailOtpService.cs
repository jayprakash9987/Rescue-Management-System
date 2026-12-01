using System.Security.Cryptography;
using System.Text;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.DataProtection;
using MongoDB.Bson;
using MongoDB.Driver;

namespace DisasterRescueSystem.Services;

public enum EmailOtpVerificationResult
{
    Verified,
    Invalid,
    Expired,
    AttemptsExceeded
}

public sealed class OtpRequestTooSoonException : Exception
{
}

public sealed class EmailOtpService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SendCooldown = TimeSpan.FromSeconds(60);
    private const int MaximumAttempts = 5;

    private readonly MongoOperationalStore _mongo;
    private readonly IDataProtector _protector;
    private readonly IEmailSender _emailSender;

    public EmailOtpService(
        MongoOperationalStore mongo,
        IDataProtectionProvider dataProtectionProvider,
        IEmailSender emailSender)
    {
        _mongo = mongo;
        _protector = dataProtectionProvider.CreateProtector("RESQNET.EmailOtp.v1");
        _emailSender = emailSender;
    }

    public async Task<EmailOtpChallenge> IssueAndSendAsync(ApplicationUser user)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
            throw new EmailDeliveryException("The account does not have a valid email address.");

        var now = DateTime.UtcNow;
        var lastSentChallenge = await _mongo.EmailOtpChallenges
            .Find(challenge => challenge.UserId == user.Id)
            .SortByDescending(challenge => challenge.CreatedAtUtc)
            .FirstOrDefaultAsync();
        var lastSentAt = lastSentChallenge?.CreatedAtUtc;

        if (lastSentAt is DateTime sentAt && sentAt > now.Subtract(SendCooldown))
            throw new OtpRequestTooSoonException();

        var sendLocks = _mongo.Database.GetCollection<BsonDocument>("EmailOtpSendLocks");
        var lockFilter = Builders<BsonDocument>.Filter.Eq("_id", user.Id)
            & (Builders<BsonDocument>.Filter.Exists("lastSentAtUtc", false)
                | Builders<BsonDocument>.Filter.Lte("lastSentAtUtc", now.Subtract(SendCooldown)));
        try
        {
            var sendLock = await sendLocks.FindOneAndUpdateAsync(
                lockFilter,
                Builders<BsonDocument>.Update.Set("lastSentAtUtc", now),
                new FindOneAndUpdateOptions<BsonDocument> { IsUpsert = true, ReturnDocument = ReturnDocument.After });
            if (sendLock is null)
                throw new OtpRequestTooSoonException();
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == 11000)
        {
            throw new OtpRequestTooSoonException();
        }

        await _mongo.EmailOtpChallenges.DeleteManyAsync(challenge => challenge.ExpiresAtUtc < now.AddDays(-1));

        await _mongo.EmailOtpChallenges.UpdateManyAsync(
            challenge => challenge.UserId == user.Id && challenge.ConsumedAtUtc == null,
            Builders<EmailOtpChallenge>.Update.Set(challenge => challenge.ConsumedAtUtc, now));

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var challenge = new EmailOtpChallenge
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            ProtectedCode = _protector.Protect(code),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(CodeLifetime)
        };

        await _mongo.EmailOtpChallenges.InsertOneAsync(challenge);

        try
        {
            await _emailSender.SendSignInCodeAsync(user.Email, code, CodeLifetime);
        }
        catch (EmailDeliveryException)
        {
            challenge.ConsumedAtUtc = DateTime.UtcNow;
            await _mongo.EmailOtpChallenges.UpdateOneAsync(
                item => item.Id == challenge.Id,
                Builders<EmailOtpChallenge>.Update.Set(item => item.ConsumedAtUtc, challenge.ConsumedAtUtc));
            throw;
        }

        return challenge;
    }

    public async Task<EmailOtpVerificationResult> VerifyAsync(
        Guid challengeId,
        string userId,
        string submittedCode)
    {
        var challenge = await _mongo.EmailOtpChallenges.Find(item =>
            item.Id == challengeId && item.UserId == userId).FirstOrDefaultAsync();

        if (challenge is null || challenge.ConsumedAtUtc is not null || challenge.ExpiresAtUtc <= DateTime.UtcNow)
            return EmailOtpVerificationResult.Expired;

        if (challenge.FailedAttempts >= MaximumAttempts)
            return EmailOtpVerificationResult.AttemptsExceeded;

        bool matches;
        try
        {
            var expectedCode = _protector.Unprotect(challenge.ProtectedCode);
            matches = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expectedCode),
                Encoding.UTF8.GetBytes(submittedCode));
        }
        catch (CryptographicException)
        {
            return EmailOtpVerificationResult.Expired;
        }

        var now = DateTime.UtcNow;
        var updateFilter = Builders<EmailOtpChallenge>.Filter.Eq(item => item.Id, challengeId)
            & Builders<EmailOtpChallenge>.Filter.Eq(item => item.UserId, userId)
            & Builders<EmailOtpChallenge>.Filter.Eq(item => item.FailedAttempts, challenge.FailedAttempts)
            & Builders<EmailOtpChallenge>.Filter.Eq(item => item.ConsumedAtUtc, null)
            & Builders<EmailOtpChallenge>.Filter.Gt(item => item.ExpiresAtUtc, now);
        UpdateDefinition<EmailOtpChallenge> update;
        if (matches)
        {
            update = Builders<EmailOtpChallenge>.Update.Set(item => item.ConsumedAtUtc, now);
        }
        else
        {
            var nextAttemptCount = challenge.FailedAttempts + 1;
            var updates = Builders<EmailOtpChallenge>.Update.Inc(item => item.FailedAttempts, 1);
            if (nextAttemptCount >= MaximumAttempts)
                updates = updates.Set(item => item.ConsumedAtUtc, now);
            update = updates;
        }

        var result = await _mongo.EmailOtpChallenges.UpdateOneAsync(updateFilter, update);
        if (result.ModifiedCount == 0)
            return EmailOtpVerificationResult.Expired;
        if (matches) return EmailOtpVerificationResult.Verified;
        return challenge.FailedAttempts + 1 >= MaximumAttempts
            ? EmailOtpVerificationResult.AttemptsExceeded
            : EmailOtpVerificationResult.Invalid;
    }
}
