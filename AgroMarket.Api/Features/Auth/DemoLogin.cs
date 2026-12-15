using AgroMarket.Api.Common;
using AgroMarket.Api.Database;
using AgroMarket.Api.Database.Entities;
using AgroMarket.Api.Infrastructure.Auth;
using FluentValidation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AgroMarket.Api.Features.Auth;

public static class DemoLogin
{
    public sealed record Request(string PhoneNumber);

    public sealed class Validator : AbstractValidator<Request>
    {
        public Validator()
        {
            RuleFor(x => x.PhoneNumber)
                .NotEmpty()
                .Must(phone => PhoneNumberNormalizer.IsValidE164(PhoneNumberNormalizer.Normalize(phone)))
                .WithMessage("PhoneNumber must be a valid E.164 phone number.");
        }
    }

    public static async Task<Results<Ok<VerifyOtp.Response>, ProblemHttpResult>> Handle(
        Request request,
        AppDbContext db,
        JwtTokenService tokenService,
        IOptions<AuthBootstrapOptions> bootstrapOptions,
        CancellationToken cancellationToken)
    {
        var bootstrap = bootstrapOptions.Value;
        var normalizedPhone = PhoneNumberNormalizer.Normalize(request.PhoneNumber);

        var preset = DatabaseSeeder.DefaultBootstrapAccounts
            .FirstOrDefault(a => PhoneNumberNormalizer.Normalize(a.PhoneNumber) == normalizedPhone);

        if (!bootstrap.EnableBootstrapDemoOtp || (!bootstrap.IsBootstrapPhone(normalizedPhone) && preset is null))
        {
            return TypedResults.Problem(
                title: "Demo login disabled",
                detail: "Fast demo sign-in is only enabled for pre-seeded bootstrap accounts when demo mode is active.",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var now = DateTimeOffset.UtcNow;
        var user = await db.Users
            .FirstOrDefaultAsync(u => u.PhoneNumber == normalizedPhone, cancellationToken);

        var isNewUser = user is null;
        if (user is null)
        {
            var isBootstrapAdmin = bootstrap.BootstrapAdminPhones
                .Select(PhoneNumberNormalizer.Normalize)
                .Contains(normalizedPhone, StringComparer.Ordinal);
            var isBootstrapFarmer = bootstrap.BootstrapFarmerPhones
                .Select(PhoneNumberNormalizer.Normalize)
                .Contains(normalizedPhone, StringComparer.Ordinal);
            var isBootstrapRestaurant = bootstrap.BootstrapRestaurantPhones
                .Select(PhoneNumberNormalizer.Normalize)
                .Contains(normalizedPhone, StringComparer.Ordinal);
            var isBootstrapDriver = bootstrap.BootstrapDriverPhones
                .Select(PhoneNumberNormalizer.Normalize)
                .Contains(normalizedPhone, StringComparer.Ordinal);

            var resolvedRole = preset?.Role
                ?? (isBootstrapAdmin ? UserRole.Admin
                    : isBootstrapDriver ? UserRole.Driver
                    : isBootstrapFarmer ? UserRole.Farmer
                    : isBootstrapRestaurant ? UserRole.Restaurant
                    : UserRole.Restaurant);

            var resolvedVerified = preset?.IsVerified
                ?? (isBootstrapAdmin || isBootstrapDriver || isBootstrapFarmer || isBootstrapRestaurant);

            user = new User
            {
                Id = preset?.Id ?? Guid.NewGuid(),
                PhoneNumber = normalizedPhone,
                FullName = preset?.FullName ?? normalizedPhone,
                Role = resolvedRole,
                IsVerified = resolvedVerified,
                CreatedAt = now
            };
            db.Users.Add(user);

            if (preset is not null)
            {
                db.BusinessProfiles.Add(new BusinessProfile
                {
                    UserId = user.Id,
                    BusinessName = preset.BusinessName,
                    Region = preset.Region,
                    Address = preset.Address,
                    Latitude = preset.Latitude,
                    Longitude = preset.Longitude,
                    PreferredDeliveryWindow = preset.PreferredDeliveryWindow,
                    TaxId = preset.TaxId
                });
            }
        }
        else if (user.IsSuspended)
        {
            return TypedResults.Problem(
                title: "Account suspended",
                detail: string.IsNullOrWhiteSpace(user.SuspendedReason)
                    ? "Your account has been suspended. Please contact AgroMarket support."
                    : $"Your account has been suspended: {user.SuspendedReason}",
                statusCode: StatusCodes.Status403Forbidden);
        }

        var pair = tokenService.IssueTokenPair(user);

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = SecretHasher.Sha256Hex(pair.RefreshToken),
            ExpiresAt = pair.RefreshTokenExpiresAt,
            CreatedAt = now
        });

        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new VerifyOtp.Response(
            pair.AccessToken,
            pair.AccessTokenExpiresAt,
            pair.RefreshToken,
            pair.RefreshTokenExpiresAt,
            isNewUser,
            new VerifyOtp.UserSummary(
                user.Id,
                user.PhoneNumber,
                user.FullName,
                user.Role,
                user.IsVerified,
                user.TelegramChatId)));
    }
}
