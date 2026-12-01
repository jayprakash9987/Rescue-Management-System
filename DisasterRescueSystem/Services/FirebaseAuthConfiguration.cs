using FirebaseAdmin.Auth;

namespace DisasterRescueSystem.Services;

public sealed class FirebaseAuthConfiguration(
    FirebaseAuth? adminAuth,
    FirebaseWebConfig? webConfig)
{
    public FirebaseAuth? AdminAuth { get; } = adminAuth;
    public FirebaseWebConfig? WebConfig { get; } = webConfig;
    public bool IsEnabled => AdminAuth is not null && WebConfig is not null;
}

public sealed record FirebaseWebConfig(
    string ApiKey,
    string AuthDomain,
    string ProjectId,
    string StorageBucket,
    string MessagingSenderId,
    string AppId);
