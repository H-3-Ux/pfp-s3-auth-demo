// PFP - Export to S3 authentication demo
// -----------------------------------------------------------------------------
// This console app copies what the OnBase Unity script "Export to S3" will do:
//
//   STEP 1  Load config      (key, secret, region, bucket, prefix)
//   STEP 2  Authenticate     (build signed AWS credentials)
//   STEP 3  Verify identity  (STS GetCallerIdentity  -> key + secret are valid)
//   STEP 4  Verify bucket    (GetBucketLocation      -> bucket + region are right)
//   STEP 5  Upload document  (PutObject              -> we have write permission)
//
// In Codespaces it talks to a local fake S3 (moto) on http://localhost:5000.
// To point it at real AWS, clear AWS_ENDPOINT_URL and set real values (see README).
//
// In the OnBase Unity script only STEP 1, 2 and 5 are needed. STEP 3 and 4 are
// for testing. The document comes from args.Document instead of a local file.
// -----------------------------------------------------------------------------

using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SecurityToken;
using Amazon.SecurityToken.Model;

// ---------- STEP 1: Load config ----------
// Never hard-code the key/secret. Here they come from environment variables.
// In OnBase, read them from wherever the GL Life Claims script reads them
// (encrypted config, Workflow property, or server credential profile).
string accessKey = Env("AWS_ACCESS_KEY_ID");
string secretKey = Env("AWS_SECRET_ACCESS_KEY");
string region    = Env("AWS_REGION", "us-east-1");
string bucket    = Env("PFP_BUCKET", "pfp-demo-bucket");
string prefix    = Env("PFP_PREFIX", "pfp/inbound");
string? endpoint = Environment.GetEnvironmentVariable("AWS_ENDPOINT_URL"); // fake S3 only
string filePath  = args.Length > 0 ? args[0] : "samples/AIL_BeneficiaryChange_123456789_20261227.pdf";

Console.WriteLine("STEP 1  Config loaded");
Console.WriteLine($"        Key ID : {Mask(accessKey)}");
Console.WriteLine($"        Region : {region}");
Console.WriteLine($"        Bucket : {bucket}");
Console.WriteLine($"        Target : {(string.IsNullOrEmpty(endpoint) ? "REAL AWS" : endpoint)}");

// ---------- STEP 2: Authenticate ----------
// BasicAWSCredentials = access key + secret. The SDK uses them to sign
// (SigV4) every request. Nothing is "logged in"; each call is signed.
var credentials = new BasicAWSCredentials(accessKey, secretKey);
var regionEndpoint = RegionEndpoint.GetBySystemName(region);

var s3Config  = new AmazonS3Config { RegionEndpoint = regionEndpoint };
var stsConfig = new AmazonSecurityTokenServiceConfig { RegionEndpoint = regionEndpoint };
if (!string.IsNullOrEmpty(endpoint))
{
    // Fake S3 only: send calls to localhost instead of amazonaws.com
    s3Config.ServiceURL  = endpoint;
    s3Config.ForcePathStyle = true;
    s3Config.AuthenticationRegion = region;
    stsConfig.ServiceURL = endpoint;
    stsConfig.AuthenticationRegion = region;
}

using var s3  = new AmazonS3Client(credentials, s3Config);
using var sts = new AmazonSecurityTokenServiceClient(credentials, stsConfig);
Console.WriteLine("STEP 2  Credentials built (requests will be signed with SigV4)");

try
{
    // ---------- STEP 3: Verify identity ----------
    var me = await sts.GetCallerIdentityAsync(new GetCallerIdentityRequest());
    Console.WriteLine($"STEP 3  OK  Authenticated as {me.Arn} (account {me.Account})");

    // ---------- STEP 4: Verify bucket + region ----------
    var loc = await s3.GetBucketLocationAsync(new GetBucketLocationRequest { BucketName = bucket });
    string bucketRegion = string.IsNullOrEmpty(loc.Location?.Value) ? "us-east-1" : loc.Location.Value;
    Console.WriteLine($"STEP 4  OK  Bucket exists, region = {bucketRegion}");
    if (bucketRegion != region)
        Console.WriteLine($"        WARNING: config region {region} != bucket region {bucketRegion}");

    // ---------- STEP 5: Upload the document ----------
    // Keywords from the file name, same pattern as the Sweep:
    // Company_Category_Policy#_ReportDate.pdf
    var parts = Path.GetFileNameWithoutExtension(filePath).Split('_');
    string key = $"{prefix}/{Path.GetFileName(filePath)}";

    var put = new PutObjectRequest
    {
        BucketName  = bucket,
        Key         = key,
        FilePath    = filePath,          // Unity: InputStream = pageData.Stream
        ContentType = "application/pdf",
    };
    // Optional: send OnBase keywords along as S3 metadata
    if (parts.Length >= 4)
    {
        put.Metadata.Add("company",     parts[0]);
        put.Metadata.Add("category",    parts[1]);
        put.Metadata.Add("policy",      parts[2]);
        put.Metadata.Add("report-date", parts[3]);
    }

    var res = await s3.PutObjectAsync(put);
    Console.WriteLine($"STEP 5  OK  Uploaded s3://{bucket}/{key} (HTTP {(int)res.HttpStatusCode})");
    return 0;
}
catch (AmazonServiceException ex)
{
    // Same table as the README: the error code tells you which value is wrong.
    Console.WriteLine($"FAILED  {ex.ErrorCode}: {ex.Message}");
    Console.WriteLine("        Meaning: " + Explain(ex.ErrorCode));
    return 1;
}
catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
{
    Console.WriteLine($"FAILED  Network: {ex.Message}");
    Console.WriteLine("        Meaning: cannot reach S3 (firewall / proxy / endpoint).");
    return 1;
}

// ---------- helpers ----------
static string Env(string name, string? fallback = null) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v
    : fallback ?? throw new InvalidOperationException($"Missing environment variable {name}");

static string Mask(string s) => s.Length <= 4 ? "****" : new string('*', s.Length - 4) + s[^4..];

static string Explain(string? code) => code switch
{
    "InvalidAccessKeyId" or "InvalidClientTokenId" => "access key is wrong or disabled",
    "SignatureDoesNotMatch"                        => "secret key is wrong",
    "NoSuchBucket"                                 => "bucket name is wrong",
    "PermanentRedirect" or "AuthorizationHeaderMalformed" => "region is wrong",
    "AccessDenied"                                 => "credentials OK, but no permission on this bucket/path (ask for s3:PutObject)",
    _                                              => "see AWS error code docs",
};
