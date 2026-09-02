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

        // Resolve credenciais via variável de ambiente (Render)
        var gcpJson = Environment.GetEnvironmentVariable("GCP_CREDENTIALS");
        GoogleCredential credential;

        if (!string.IsNullOrWhiteSpace(gcpJson))
        {
            var tempKeyFilePath = Path.Combine(Path.GetTempPath(), "gcp-key.json");
            File.WriteAllText(tempKeyFilePath, gcpJson);
            Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", tempKeyFilePath);
        }

        credential = GoogleCredential.GetApplicationDefault();

        // Evita erro de inicialização duplicada do Firebase App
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
