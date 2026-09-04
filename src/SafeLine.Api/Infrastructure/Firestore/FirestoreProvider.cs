using Google.Cloud.Firestore;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;

namespace SafeLine.Api.Infrastructure.Firestore;

public class FirestoreProvider
{
    private readonly FirestoreDb _firestoreDb;

    public FirestoreProvider(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var projectId = configuration["Firebase:ProjectId"]
            ?? throw new InvalidOperationException("Firebase:ProjectId não configurado.");

        var gcpJson = Environment.GetEnvironmentVariable("GCP_CREDENTIALS");
        var configuredCredentialPath = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        GoogleCredential credential;

        if (!string.IsNullOrWhiteSpace(gcpJson))
        {
            credential = Google.Apis.Auth.OAuth2.CredentialFactory
                .FromJson<Google.Apis.Auth.OAuth2.ServiceAccountCredential>(gcpJson)
                .ToGoogleCredential();
        }
        else if (!string.IsNullOrWhiteSpace(configuredCredentialPath) && File.Exists(configuredCredentialPath))
        {
            credential = Google.Apis.Auth.OAuth2.CredentialFactory
                .FromFile<Google.Apis.Auth.OAuth2.ServiceAccountCredential>(configuredCredentialPath)
                .ToGoogleCredential();
        }
        else
        {
            var localCredentialPath = Path.GetFullPath(
                Path.Combine(environment.ContentRootPath, "..", "..", "firebase-credentials.json"));

            credential = File.Exists(localCredentialPath)
                ? Google.Apis.Auth.OAuth2.CredentialFactory
                    .FromFile<Google.Apis.Auth.OAuth2.ServiceAccountCredential>(localCredentialPath)
                    .ToGoogleCredential()
                : GoogleCredential.GetApplicationDefault();
        }

        if (FirebaseApp.DefaultInstance == null)
        {
            FirebaseApp.Create(new AppOptions
            {
                Credential = credential,
                ProjectId = projectId
            });
        }

        _firestoreDb = new FirestoreDbBuilder
        {
            ProjectId = projectId,
            Credential = credential
        }.Build();
    }

    public FirestoreDb GetDb() => _firestoreDb;
}