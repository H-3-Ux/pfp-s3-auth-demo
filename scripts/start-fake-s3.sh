#!/usr/bin/env bash
# Starts a fake S3 (moto) on port 5000 and creates the demo bucket.
# Only for practice. Real AWS is not touched.
set -e
export PATH="$HOME/.local/bin:$PATH"

if ! curl -s http://localhost:5000 >/dev/null 2>&1; then
  nohup moto_server -H 0.0.0.0 -p 5000 > /tmp/moto.log 2>&1 &
  for i in $(seq 1 20); do curl -s http://localhost:5000 >/dev/null 2>&1 && break; sleep 0.5; done
fi

aws --endpoint-url http://localhost:5000 s3api create-bucket \
    --bucket "${PFP_BUCKET:-pfp-demo-bucket}" >/dev/null 2>&1 || true
echo "Fake S3 running on http://localhost:5000, bucket: ${PFP_BUCKET:-pfp-demo-bucket}"
