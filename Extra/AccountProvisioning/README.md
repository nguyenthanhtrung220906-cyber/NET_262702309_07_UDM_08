# AU-02 - Account Provisioning

## 1. Chức năng

AU-02 cung cấp hai chế độ khởi tạo tài khoản:

### Tài khoản ban đầu

- Số lượng: đúng 6 tài khoản.
- ProfileCompleted = false.
- UID được cấp từ 000001.

### Tài khoản kiểm thử

- Số lượng: từ 1 đến 32 tài khoản.
- ProfileCompleted = true.
- Lưu trong thư mục dữ liệu riêng.

Mật khẩu được xử lý bằng PasswordHasher trước khi lưu vào accounts.json.

## 2. File JSON đầu vào

Tạo file JSON ở bên ngoài repository.

Ví dụ:

[
  {
    "username": "user001",
    "password": "REPLACE_WITH_PASSWORD"
  },
  {
    "username": "user002",
    "password": "REPLACE_WITH_PASSWORD"
  }
]

Đối với chế độ tạo tài khoản ban đầu, file phải có đúng 6 tài khoản.

Đối với chế độ kiểm thử, file có từ 1 đến 32 tài khoản.

## 3. Tạo tài khoản ban đầu

```bash
dotnet run --project Code/Server/Chat.Server.csproj -- --provision --input "C:\secure\initial-accounts.json" --output "Code/Server/data/accounts.json" --report "C:\secure\provision-report.log"
```

## 4. Tạo tài khoản kiểm thử

```bash
dotnet run --project Code/Server/Chat.Server.csproj -- --provision-test --input "C:\secure\test-accounts.json" --output "Code/Server/data-test/accounts.json" --report "C:\secure\test-report.log"
```

## 5. Lưu ý bảo mật

- File JSON chứa mật khẩu phải nằm ngoài repository.
- Không commit mật khẩu thật lên GitHub.
- Không commit accounts.json chứa tài khoản thật.
- Không ghi mật khẩu vào log.
- Không sử dụng tài khoản kiểm thử trong môi trường thực tế.
- Tài khoản kiểm thử phải sử dụng kho dữ liệu riêng.

## 6. Tích hợp CLI

CLI cung cấp phương thức:

AccountProvisioningCli.TryHandle(string[] args, out int exitCode)

