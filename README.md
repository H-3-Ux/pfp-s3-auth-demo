# PFP – Export to S3 authentication demo

Practice the AWS S3 authentication used by the OnBase **Export to S3** Unity script,
in GitHub Codespaces, against a **fake S3** (moto). No real AWS keys are needed.

## How authentication works (short)

- **OnBase:** no login in the script. The workflow session is already open.
- **AWS:** every request is signed with **Access Key + Secret** (SigV4).
  You need 4 values: **Key ID, Secret, Region, Bucket** (plus a path prefix).

## Run it in Codespaces

1. Push this folder to a new GitHub repo.
2. Repo → **Code → Codespaces → Create codespace on main**.
   It installs .NET 8, AWS CLI and the fake S3, then starts the fake S3 on port 5000.
3. In the terminal:

```bash
# A. Check the 4 values with AWS CLI
bash scripts/verify-cli.sh

# B. Same checks + upload from C# (what the Unity script does)
dotnet run --project src/PfpS3Demo
```

Expected output from B:

```
STEP 1  Config loaded
STEP 2  Credentials built (requests will be signed with SigV4)
STEP 3  OK  Authenticated as arn:aws:sts::123456789012:user/moto
STEP 4  OK  Bucket exists, region = us-east-1
STEP 5  OK  Uploaded s3://pfp-demo-bucket/pfp/inbound/AIL_BeneficiaryChange_123456789_20261227.pdf (HTTP 200)
```

4. Try a failure:

```bash
PFP_BUCKET=wrong-bucket dotnet run --project src/PfpS3Demo   # -> NoSuchBucket
```

> The fake S3 accepts any key/secret. A wrong key or secret only fails on real AWS.

## The 5 steps (same in the Unity script)

| Step | Demo (Program.cs) | Unity script |
|---|---|---|
| 1 Load config | environment variables | same source as the GL Life Claims script |
| 2 Authenticate | `new BasicAWSCredentials(key, secret)` | same |
| 3 Verify identity | `GetCallerIdentity` | test only, not needed |
| 4 Verify bucket/region | `GetBucketLocation` | test only, not needed |
| 5 Upload | `PutObject` with `FilePath` | `PutObject` with `InputStream = pageData.Stream` |

See `src/UnityScript_ExportToS3.cs.txt` for the Unity version.

## Replicate on the real server (TEST)

Run on the **workflow/timer server**, with approval. Use the real values; do not commit them.

PowerShell:

```powershell
Remove-Item Env:AWS_ENDPOINT_URL -ErrorAction SilentlyContinue
$env:AWS_ACCESS_KEY_ID     = "<real key id>"
$env:AWS_SECRET_ACCESS_KEY = "<real secret>"
$env:AWS_REGION            = "us-east-1"        # confirm
$env:PFP_BUCKET            = "<PFP bucket>"
$env:PFP_PREFIX            = "<PFP path>"

Test-NetConnection s3.$env:AWS_REGION.amazonaws.com -Port 443
aws sts get-caller-identity
aws s3api get-bucket-location --bucket $env:PFP_BUCKET
aws s3 cp .\pfp_test.txt "s3://$env:PFP_BUCKET/$env:PFP_PREFIX/pfp_test.txt"
```

Afterwards: clear the variables and ask the AWS team to delete the test file.

## Error codes

| Error | Meaning |
|---|---|
| `InvalidAccessKeyId` | key wrong or disabled |
| `SignatureDoesNotMatch` | secret wrong |
| `NoSuchBucket` | bucket name wrong |
| `PermanentRedirect` / `AuthorizationHeaderMalformed` | region wrong |
| `AccessDenied` | credentials OK, no permission on bucket/path (`s3:PutObject`) |
| Timeout | firewall / proxy |

## Never

- Commit real keys to GitHub (use Codespaces secrets or env vars).
- Paste the secret into chat, email or tickets.
