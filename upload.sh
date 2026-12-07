#!/data/data/com.termux/files/usr/bin/bash
UA="Mozilla/5.0 (Linux; Android 13) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Mobile Safari/537.36"
AUTH_HOST="apis.roblox"
LOGOUT_URL="https://auth.roblox"

CSRF1=$(curl -s -i -X POST "${LOGOUT_URL}.com/v2/logout" -H "User-Agent: $UA" | grep -i "x-csrf-token:" | awk '{print $2}' | tr -d '\r')

QL_CREATE="https://${AUTH_HOST}.com/auth-token-service/v1/login/create"
RESP=$(curl -s -X POST "$QL_CREATE" \
  -H "User-Agent: $UA" \
  -H "X-CSRF-TOKEN: $CSRF1" \
  -H "Content-Type: application/json" \
  -d '{}')

CODE=$(echo "$RESP" | jq -r '.code')
PRIVATE_KEY=$(echo "$RESP" | jq -r '.privateKey')

echo "========================================"
echo "OPEN ROBLOX APP -> MORE -> QUICK LOGIN"
echo "ENTER THIS CODE:  $CODE"
echo "========================================"
read -p "Press ENTER here in Termux AFTER you tap Confirm Login in Roblox..."

CSRF2=$(curl -s -i -X POST "${LOGOUT_URL}.com/v2/logout" -H "User-Agent: $UA" | grep -i "x-csrf-token:" | awk '{print $2}' | tr -d '\r')

QL_REDEEM="https://${AUTH_HOST}.com/auth-token-service/v1/login/redeem"
REDEEM_RAW=$(curl -s -i -X POST "$QL_REDEEM" \
  -H "User-Agent: $UA" \
  -H "X-CSRF-TOKEN: $CSRF2" \
  -H "Content-Type: application/json" \
  -d "{\"code\":\"$CODE\",\"privateKey\":\"$PRIVATE_KEY\"}")

COOKIE=$(echo "$REDEEM_RAW" | grep -i "set-cookie:" | grep -i "\.ROBLOSECURITY=" | sed -E 's/.*\.ROBLOSECURITY=([^;]+).*/\1/' | tr -d '\r')

echo "Cookie length: ${#COOKIE}"
if [ -z "$COOKIE" ]; then
  echo "Redeem response:"
  echo "$REDEEM_RAW" | tail -n 12
  exit 1
fi

CSRF3=$(curl -s -i -X POST "${LOGOUT_URL}.com/v2/logout" \
  -H "User-Agent: $UA" \
  -H "Cookie: .ROBLOSECURITY=$COOKIE" | grep -i "x-csrf-token:" | awk '{print $2}' | tr -d '\r')

DATA_HOST="data.roblox"
UPLOAD_URL="https://${DATA_HOST}.com/Data/Upload.ashx?assetid=80034148643015"
FILE="$HOME/storage/downloads/Leonida_Phase1_Package/Leonida_Phase1.rbxlx"

curl -i -X POST "$UPLOAD_URL" \
  -H "Cookie: .ROBLOSECURITY=$COOKIE" \
  -H "X-CSRF-TOKEN: $CSRF3" \
  -H "User-Agent: Roblox/WinInet" \
  -H "Content-Type: application/xml" \
  --data-binary "@$FILE"
