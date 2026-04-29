#!/usr/bin/env bash
# Bootstrap a new project from the Modular Monolith template.
#
# What this script does:
#   1. Collect project values from you
#   2. Replace REPLACE_WITH_* placeholders in all Terraform config files
#   3. Create the S3 state bucket and DynamoDB lock table (AWS CLI)
#   4. Apply core-shared/ locally (Route53 zone, ACM cert, GitHub OIDC + IAM role)
#   5. Set GitHub secrets and variables via the gh CLI
#   6. Print the Route53 nameservers for you to set at your domain registrar
#
# After running this script, trigger the Deploy workflow in GitHub Actions.
# Everything from that point forward is fully automated.
#
# Prerequisites:
#   - aws CLI configured with admin-level credentials (access key or SSO)
#   - gh CLI installed and authenticated (gh auth login)
#   - terraform CLI >= 1.5
#   - An ENCRYPTION_KEY value (base64-encoded AES-256 key) for the .NET app

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TERRAFORM_DIR="$SCRIPT_DIR"

# ─── Colour helpers ───────────────────────────────────────────────────────────
bold=$'\e[1m'
cyan=$'\e[36m'
green=$'\e[32m'
yellow=$'\e[33m'
red=$'\e[31m'
reset=$'\e[0m'

info()    { echo "${cyan}→ $*${reset}"; }
success() { echo "${green}✓ $*${reset}"; }
warn()    { echo "${yellow}⚠ $*${reset}"; }
die()     { echo "${red}✗ $*${reset}" >&2; exit 1; }

ask() {
  local prompt="$1" default="${2:-}"
  local val
  if [[ -n "$default" ]]; then
    read -rp "${bold}${prompt}${reset} [${default}]: " val
    echo "${val:-$default}"
  else
    read -rp "${bold}${prompt}${reset}: " val
    echo "$val"
  fi
}

ask_secret() {
  local prompt="$1"
  local val
  read -rsp "${bold}${prompt}${reset}: " val
  echo
  echo "$val"
}

ask_yn() {
  local prompt="$1"
  local val
  read -rp "${bold}${prompt}${reset} [y/N]: " val
  [[ "${val,,}" == "y" || "${val,,}" == "yes" ]]
}

require_cmd() {
  command -v "$1" &>/dev/null || die "'$1' is required but not installed."
}

# ─── Check prerequisites ──────────────────────────────────────────────────────
require_cmd aws
require_cmd terraform
require_cmd gh

echo
echo "${bold}╔══════════════════════════════════════════════════════╗${reset}"
echo "${bold}║   Modular Monolith Template — Terraform Bootstrap    ║${reset}"
echo "${bold}╚══════════════════════════════════════════════════════╝${reset}"
echo
echo "This script bootstraps your AWS infrastructure end-to-end."
echo "After it completes, every subsequent deploy runs through GitHub Actions."
echo

# ─── Collect project values ───────────────────────────────────────────────────
PROJECT_NAME=$(ask "Project name (resource prefix, e.g. my-project)" "modular-template")
GITHUB_ORG=$(ask "GitHub organization name")
GITHUB_REPO=$(ask "GitHub repository name")
AWS_REGION=$(ask "AWS region" "us-east-1")
AWS_ACCOUNT_ID=$(aws sts get-caller-identity --query Account --output text 2>/dev/null || ask "AWS account ID (12 digits)")
DOMAIN=$(ask "Base domain (e.g. example.com)")
STATE_BUCKET=$(ask "S3 state bucket name (globally unique)")
LOCK_TABLE=$(ask "DynamoDB lock table name" "terraform-state-lock")

echo
echo "${bold}Sensitive values — input is hidden:${reset}"
ENCRYPTION_KEY=$(ask_secret "ENCRYPTION_KEY (base64 AES-256, or press Enter to generate one)")
if [[ -z "$ENCRYPTION_KEY" ]]; then
  ENCRYPTION_KEY=$(openssl rand -base64 32)
  echo "  Generated: ${ENCRYPTION_KEY}"
fi

# Derived values
ECR_REGISTRY="${AWS_ACCOUNT_ID}.dkr.ecr.${AWS_REGION}.amazonaws.com"
CERT_DOMAIN="*.${DOMAIN}"

echo
info "Summary:"
echo "  Project:      ${PROJECT_NAME}"
echo "  GitHub:       ${GITHUB_ORG}/${GITHUB_REPO}"
echo "  Region:       ${AWS_REGION}"
echo "  Account:      ${AWS_ACCOUNT_ID}"
echo "  Domain:       ${DOMAIN}  (cert: ${CERT_DOMAIN})"
echo "  ECR registry: ${ECR_REGISTRY}"
echo "  State bucket: ${STATE_BUCKET}"
echo "  Lock table:   ${LOCK_TABLE}"
echo

# ─── Replace placeholders in all Terraform files ──────────────────────────────
info "Replacing placeholders in Terraform config files..."

replace_in_file() {
  local file="$1" from="$2" to="$3"
  if grep -qF "$from" "$file" 2>/dev/null; then
    sed -i "s|${from}|${to}|g" "$file"
  fi
}

find "$TERRAFORM_DIR" -type f \( -name "*.tf" -o -name "*.tfvars" \) | while read -r file; do
  replace_in_file "$file" "REPLACE_WITH_PROJECT_NAME"         "$PROJECT_NAME"
  replace_in_file "$file" "REPLACE_WITH_YOUR_TF_STATE_BUCKET" "$STATE_BUCKET"
  replace_in_file "$file" "REPLACE_WITH_YOUR_DOMAIN"          "$DOMAIN"
  replace_in_file "$file" "REPLACE_WITH_GITHUB_ORG"           "$GITHUB_ORG"
  replace_in_file "$file" "REPLACE_WITH_GITHUB_REPO"          "$GITHUB_REPO"
  replace_in_file "$file" "REPLACE_WITH_ECR_ACCOUNT_ID"       "$AWS_ACCOUNT_ID"
done

success "Placeholders replaced."

# ─── Create S3 state bucket ───────────────────────────────────────────────────
info "Creating S3 state bucket: ${STATE_BUCKET}"

if aws s3api head-bucket --bucket "$STATE_BUCKET" 2>/dev/null; then
  warn "Bucket already exists — skipping creation."
else
  if [[ "$AWS_REGION" == "us-east-1" ]]; then
    aws s3api create-bucket \
      --bucket "$STATE_BUCKET" \
      --region "$AWS_REGION"
  else
    aws s3api create-bucket \
      --bucket "$STATE_BUCKET" \
      --region "$AWS_REGION" \
      --create-bucket-configuration LocationConstraint="$AWS_REGION"
  fi

  aws s3api put-bucket-versioning \
    --bucket "$STATE_BUCKET" \
    --versioning-configuration Status=Enabled

  aws s3api put-bucket-encryption \
    --bucket "$STATE_BUCKET" \
    --server-side-encryption-configuration '{
      "Rules": [{
        "ApplyServerSideEncryptionByDefault": {"SSEAlgorithm": "AES256"},
        "BucketKeyEnabled": true
      }]
    }'

  aws s3api put-public-access-block \
    --bucket "$STATE_BUCKET" \
    --public-access-block-configuration \
      "BlockPublicAcls=true,IgnorePublicAcls=true,BlockPublicPolicy=true,RestrictPublicBuckets=true"

  success "S3 bucket created."
fi

# ─── Create DynamoDB lock table ───────────────────────────────────────────────
info "Creating DynamoDB lock table: ${LOCK_TABLE}"

if aws dynamodb describe-table --table-name "$LOCK_TABLE" --region "$AWS_REGION" &>/dev/null; then
  warn "Table already exists — skipping creation."
else
  aws dynamodb create-table \
    --table-name "$LOCK_TABLE" \
    --attribute-definitions AttributeName=LockID,AttributeType=S \
    --key-schema AttributeName=LockID,KeyType=HASH \
    --billing-mode PAY_PER_REQUEST \
    --region "$AWS_REGION"
  success "DynamoDB lock table created."
fi

# ─── Apply core-shared/ locally ───────────────────────────────────────────────
echo
info "Applying core-shared/ (Route53 zone, ACM cert, GitHub OIDC, IAM role)..."
echo "  This will take 2-3 minutes while the ACM certificate validates."
echo

cd "${TERRAFORM_DIR}/core-shared"

terraform init \
  -backend-config="bucket=${STATE_BUCKET}" \
  -backend-config="key=core-shared/terraform.tfstate" \
  -backend-config="region=${AWS_REGION}" \
  -backend-config="dynamodb_table=${LOCK_TABLE}" \
  -reconfigure \
  -input=false

terraform apply \
  -var-file="config/main.tfvars" \
  -auto-approve \
  -input=false

DEPLOY_ROLE_ARN=$(terraform output -raw github_actions_role_arn)
mapfile -t NAMESERVERS < <(terraform output -json nameservers | python3 -c "import sys,json; [print(ns) for ns in json.load(sys.stdin)]")

cd "$TERRAFORM_DIR"
success "core-shared/ applied. GitHub Actions IAM role: ${DEPLOY_ROLE_ARN}"

# ─── Set GitHub secrets and variables ─────────────────────────────────────────
echo
info "Setting GitHub secrets and variables..."

REPO_FLAG="--repo ${GITHUB_ORG}/${GITHUB_REPO}"

gh variable set PROJECT_NAME        --body "$PROJECT_NAME"      $REPO_FLAG
gh variable set AWS_REGION          --body "$AWS_REGION"        $REPO_FLAG
gh variable set AWS_DEPLOY_ROLE_ARN --body "$DEPLOY_ROLE_ARN"   $REPO_FLAG
gh variable set TF_STATE_BUCKET     --body "$STATE_BUCKET"      $REPO_FLAG
gh variable set TF_STATE_LOCK_TABLE --body "$LOCK_TABLE"        $REPO_FLAG
gh variable set ECR_REGISTRY        --body "$ECR_REGISTRY"      $REPO_FLAG

gh secret set ENCRYPTION_KEY --body "$ENCRYPTION_KEY" $REPO_FLAG

success "GitHub secrets and variables set."

# ─── Print nameservers ────────────────────────────────────────────────────────
echo
echo "${bold}${yellow}━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━${reset}"
echo "${bold}${yellow}  ACTION REQUIRED — Update your domain registrar         ${reset}"
echo "${bold}${yellow}━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━${reset}"
echo
echo "Set the nameservers for ${bold}${DOMAIN}${reset} to:"
echo
for ns in "${NAMESERVERS[@]}"; do
  echo "    ${ns}"
done
echo
echo "Once DNS propagates (usually 5–30 minutes), the ACM certificate"
echo "will auto-renew and all subsequent applies will work end-to-end."
echo

# ─── Done ─────────────────────────────────────────────────────────────────────
echo "${bold}${green}Bootstrap complete!${reset}"
echo
echo "Next steps:"
echo "  1. ${bold}Update nameservers${reset} at your registrar (see above)"
echo "  2. ${bold}First-time infra deploy${reset}: Actions → Deploy → Run workflow → select 'dev'"
echo "     This provisions network, ECS, Aurora, runs EF migrations, and deploys all services."
echo "  3. ${bold}From then on, push code${reset} — images build and deploy automatically:"
echo "     push to 'development' → builds images → deploys to dev"
echo "     push to 'main'        → builds images → deploys to prod"
echo "     For QUA: Actions → Deploy Module → select 'qua' (must be on development branch)"
