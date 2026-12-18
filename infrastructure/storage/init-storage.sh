#!/bin/sh

set -eu

: "${S3_ENDPOINT:?S3_ENDPOINT is required}"
: "${S3_BUCKET:?S3_BUCKET is required}"

s3() {
    aws \
        --endpoint-url "$S3_ENDPOINT" \
        --cli-connect-timeout 3 \
        --cli-read-timeout 5 \
        "$@"
}

echo "Waiting for object storage..."

attempt=0

until s3 s3api list-buckets >/dev/null 2>&1; do
    attempt=$((attempt + 1))

    if [ "$attempt" -ge 30 ]; then
        echo "Object storage initialization timed out." >&2
        exit 1
    fi

    sleep 2
done

echo "Object storage is available."

if s3 s3api head-bucket --bucket "$S3_BUCKET" >/dev/null 2>&1; then
    echo "Bucket already exists: $S3_BUCKET"
else
    echo "Creating bucket: $S3_BUCKET"

    s3 s3api create-bucket \
        --bucket "$S3_BUCKET"
fi

s3 s3api head-bucket --bucket "$S3_BUCKET"

echo "Object storage initialization completed."
