# Cau hinh SePay cho Ogani

## 1. Dien thong tin trong cau hinh

Khi chay local, sua `appsettings.Development.json`. Khi deploy, dat gia tri tuong ung trong bien moi truong hoac `appsettings.Production.json`.

```json
"SePay": {
  "BankName": "Vietcombank",
  "BankAccountNumber": "SO_TAI_KHOAN_NHAN_TIEN",
  "BankAccountName": "TEN_CHU_TAI_KHOAN",
  "WebhookApiKey": "MOT_CHUOI_BI_MAT_DAI_VA_NGAU_NHIEN",
  "PaymentCodePrefix": "OGANI"
}
```

`BankName` phai la bank short name duoc VietQR/SePay ho tro. Vi du: `Vietcombank`, `Techcombank`, `MB`, `ACB`.

Khong commit `WebhookApiKey` that len Git. Uu tien bien moi truong khi deploy:

```powershell
$env:SePay__BankName = "Vietcombank"
$env:SePay__BankAccountNumber = "SO_TAI_KHOAN"
$env:SePay__BankAccountName = "TEN_CHU_TAI_KHOAN"
$env:SePay__WebhookApiKey = "CHUOI_BI_MAT_CUA_BAN"
```

## 2. Tao webhook trong SePay

1. Dang nhap SePay va ket noi tai khoan ngan hang nhan tien.
2. Vao **Webhooks**, chon **Them webhook**.
3. Chon su kien **Co tien vao** va tai khoan ngan hang da cau hinh.
4. URL webhook:

```text
https://TEN-MIEN-CUA-BAN/api/sepay/webhook
```

5. Chon xac thuc **API Key**, dat gia tri bang dung `SePay:WebhookApiKey`.
6. Chon dinh dang du lieu **JSON**, bat retry khi server tra ve loi.
7. Neu co bo loc ma thanh toan, dung prefix `OGANI`.

## 3. Test local

SePay khong goi duoc `http://localhost:5000`. Chay ung dung, sau do mo tunnel HTTPS bang ngrok hoac Cloudflare Tunnel. Vi du voi ngrok:

```powershell
ngrok http 5000
```

Dung URL HTTPS do, them `/api/sepay/webhook`, vao cau hinh webhook cua SePay. Co the dung nut **Gui thu** trong SePay de kiem tra webhook.

## 4. Luong thanh toan trong project

1. Khach dat hang, project tao ma thanh toan duy nhat dang `OGANIXXXXXXXXXXXX` va QR chuyen khoan.
2. Khach chuyen dung noi dung, dung so tien.
3. SePay gui webhook ve `/api/sepay/webhook`.
4. Project kiem tra API key, ma thanh toan, tai khoan nhan va so tien.
5. Project tao don hang, tru ton kho, ap voucher va gui email xac nhan.

Khong can su dung VNPay, Google Script hay URL callback cua VNPay nua.
