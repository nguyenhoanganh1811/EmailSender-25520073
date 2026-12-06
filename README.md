# Chương trình gửi Email qua Gmail

Bài tập truyền thông với Email Server, môn NT106 (Lập trình mạng căn bản).
Sinh viên: Nguyễn Hoàng Anh, MSSV 25520073.

Ứng dụng WinForms (.NET 10) gửi email **có tiếng Việt** và **nhiều tệp đính kèm** bằng tài khoản Gmail,
qua SMTP `smtp.gmail.com:587` (STARTTLS), dùng thư viện [MailKit](https://github.com/jstedfast/MailKit).

## Chức năng

- Nhập Gmail gửi, tên hiển thị, App Password (có nút hiện/ẩn).
- Gửi tới nhiều người nhận và CC (ngăn cách bằng `;` hoặc `,`).
- Tiêu đề và nội dung tiếng Việt (mã hóa UTF-8).
- Thêm nhiều tệp đính kèm bằng nút "Thêm tệp..." hoặc kéo thả; kiểm tra giới hạn 25 MB của Gmail.
- Kiểm tra dữ liệu nhập (địa chỉ email, tiêu đề, tệp còn tồn tại).
- Hiển thị nhật ký giao thức SMTP (EHLO, STARTTLS, AUTH, MAIL FROM, RCPT TO, DATA...), phần mật khẩu bị che.
- Thông báo lỗi rõ ràng: sai App Password, Gmail từ chối, không kết nối được.

## Chuẩn bị App Password

Gmail không cho đăng nhập SMTP bằng mật khẩu tài khoản Google:

1. Bật xác minh 2 bước cho tài khoản Google.
2. Vào <https://myaccount.google.com/apppasswords>, tạo một App Password.
3. Dùng mã 16 ký tự đó ở ô "App Password" (có thể để nguyên khoảng trắng).

## Chạy chương trình

Yêu cầu: Windows, .NET SDK 10.

```bash
dotnet run --project EmailSender
```

Hoặc mở `EmailSender.slnx` bằng Visual Studio rồi bấm Start.

## Cấu trúc

| File | Vai trò |
| --- | --- |
| `EmailSender/MainForm.cs` | Giao diện, kiểm tra dữ liệu nhập, xử lý tệp đính kèm |
| `EmailSender/EmailService.cs` | Tạo email MIME (UTF-8, đính kèm) và gửi qua Gmail SMTP với STARTTLS |
| `EmailSender/Program.cs` | Điểm khởi chạy |

## Gửi email bằng phiên openssl

`tools/openssl-smtp-gmail.ps1` mở một phiên `openssl s_client -starttls smtp -connect smtp.gmail.com:587 -crlf -ign_eof -debug`
và gửi lần lượt EHLO, AUTH PLAIN, MAIL FROM, RCPT TO, DATA, QUIT (EHLO và STARTTLS đầu tiên do openssl tự gửi, thấy được nhờ `-debug`).
App Password được nhập ẩn, dòng AUTH PLAIN được che khi in ra.

```powershell
powershell -ExecutionPolicy Bypass -File tools/openssl-smtp-gmail.ps1
```

Cần openssl (có sẵn trong Git for Windows: `C:\Program Files\Git\mingw64\bin\openssl.exe`).
