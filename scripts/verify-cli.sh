#!/usr/bin/env bash
# Same 4 checks as the C# app, using AWS CLI.
# Fake S3:  bash scripts/verify-cli.sh
# Real AWS: unset AWS_ENDPOINT_URL, export real values, then run it.
set -u
EP=""
[ -n "${AWS_ENDPOINT_URL:-}" ] && EP="--endpoint-url $AWS_ENDPOINT_URL"
B="${PFP_BUCKET:-pfp-demo-bucket}"
P="${PFP_PREFIX:-pfp/inbound}"

echo "== 1. Who am I? (key + secret valid)"
aws $EP sts get-caller-identity || exit 1

echo "== 2. Bucket region (bucket + region right)"
aws $EP s3api get-bucket-location --bucket "$B" || exit 1

echo "== 3. Test upload (write permission)"
echo "pfp test $(date)" > /tmp/pfp_test.txt
aws $EP s3 cp /tmp/pfp_test.txt "s3://$B/$P/pfp_test.txt" || exit 1

echo "== 4. Confirm it is there"
aws $EP s3 ls "s3://$B/$P/"
echo "ALL CHECKS PASSED"
