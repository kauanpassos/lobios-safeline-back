using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;

namespace SafeLine.Api.Infrastructure.Security;

public sealed class DesignatedAdminBootstrap
{
    public const string TargetUserId = "Fvq5hS8VTPSLPkSlZHbLzYl2C2R2";
    public const string ConfirmationEnvironmentVariable = "SAFELINE_ADMIN_BOOTSTRAP_CONFIRM";

    private readonly FirebaseAuth _firebaseAuth;
    private readonly FirestoreDb _firestoreDb;

    public DesignatedAdminBootstrap(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
        _firebaseAuth = FirebaseAuth.GetAuth(FirebaseApp.DefaultInstance);
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!string.Equals(
                Environment.GetEnvironmentVariable(ConfirmationEnvironmentVariable),
                TargetUserId,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Defina {ConfirmationEnvironmentVariable} com o UID de destino para confirmar o bootstrap.");
        }

        var authUser = await _firebaseAuth.GetUserAsync(TargetUserId, cancellationToken);
        if (!string.Equals(
                authUser.Email,
                ApplicationAuthorization.DevelopmentAdminEmail,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "O UID de destino não pertence ao e-mail de desenvolvimento designado.");
        }

        var verifiedUser = await _firebaseAuth.UpdateUserAsync(
            new UserRecordArgs
            {
                Uid = TargetUserId,
                EmailVerified = true
            },
            cancellationToken);

        var customClaims = new Dictionary<string, object>(StringComparer.Ordinal);
        if (verifiedUser.CustomClaims is not null)
        {
            foreach (var claim in verifiedUser.CustomClaims)
            {
                customClaims[claim.Key] = claim.Value;
            }
        }

        var permissions = ApplicationAuthorization.GetEffectivePermissions(
            [ApplicationAuthorization.Admin],
            []);
        customClaims["role"] = ApplicationAuthorization.Admin;
        customClaims["roles"] = new[] { ApplicationAuthorization.Admin };
        customClaims["permissions"] = permissions;
        await _firebaseAuth.SetCustomUserClaimsAsync(
            TargetUserId,
            customClaims,
            cancellationToken);

        var userReference = _firestoreDb.Collection("users").Document(TargetUserId);
        await _firestoreDb.RunTransactionAsync(async transaction =>
        {
            var snapshot = await transaction.GetSnapshotAsync(userReference, cancellationToken);
            var now = DateTime.UtcNow;
            var authorizationVersion = snapshot.Exists
                ? checked(snapshot.ConvertTo<User>().AuthorizationVersion + 1)
                : 1;

            var userData = new Dictionary<string, object>
            {
                [nameof(User.Email)] = verifiedUser.Email!,
                [nameof(User.EmailVerified)] = true,
                [nameof(User.Roles)] = new[] { ApplicationAuthorization.Admin },
                [nameof(User.Permissions)] = permissions,
                [nameof(User.AuthorizationVersion)] = authorizationVersion,
                [nameof(User.UpdatedAt)] = now
            };

            if (!snapshot.Exists)
            {
                userData[nameof(User.CreatedAt)] = now;
            }

            transaction.Set(userReference, userData, SetOptions.MergeAll);
            return true;
        }, cancellationToken: cancellationToken);
    }
}
