# MousePals

Mèo hoặc chó thay cho con trỏ chuột trên Windows. Rê chuột thì nó chạy theo, bấm thì nó gõ chân, đổi âm lượng thì nó kêu, để yên thì nó lăn ra ngủ.

*A cat or a dog that replaces your Windows mouse cursor. [English below](#english).*

![Chó hồng và mèo đen đi theo chuột](docs/demo.gif)

## Tải và cài
1. Tải **[MousePals-Setup.exe](https://github.com/naqdigitalwork-dot/MousePals/releases/latest/download/MousePals-Setup.exe)** (một file duy nhất, luôn là bản mới nhất).
2. Mở file đó, bấm *Cài đặt*, rồi *Mở MousePals*. Không cần quyền quản trị.

Cần Windows 10 hoặc 11, bản 64-bit. App mới được thử trên Windows 11.

App chưa có chữ ký số nên lần đầu Windows có thể hiện bảng xanh "Windows protected your PC". Nếu bạn tin file này thì bấm *More info* rồi *Run anyway*, hoặc tự build từ mã nguồn bên dưới.

**Cập nhật:** khi có bản mới, bảng ở khay đồng hồ hiện nút *Cập nhật*. Bấm nút đó là xong, cài đặt cũ được giữ nguyên. **Gỡ bỏ:** Settings, Apps, Installed apps, MousePals.

**Đang dùng DogCat?** DogCat là tên cũ của app này. Bản 1.1.0 thì bấm *Cập nhật* trong app, bản cũ hơn thì tải bộ cài ở trên và mở lên. Con vật và cài đặt được giữ nguyên, bản tên cũ tự được gỡ.

**Bật hoặc tắt nhanh: Ctrl + Alt + M.** Thoát hẳn: bấm phải vào biểu tượng cạnh đồng hồ, chọn *Thoát*.

## Có gì
- Bốn con: mèo đen, mèo cam, chó đen, chó hồng.
- 16 động tác: đi, chạy, ngồi, ngủ, vươn vai, kêu, lăn tròn, chóng mặt khi bị lắc mạnh.
- Chỗ bấm luôn rõ: mèo có chấm vàng, chó có khúc xương, đầu xương chìa ra là chỗ bấm.
- Hiện được trong video quay màn hình, vì con vật chính là con trỏ của Windows.
- Đồ chơi thả ra màn hình: cuộn len cho mèo, khúc xương cho chó.
- Báo khi có bản mới, cập nhật bằng một nút.
- Chỉnh được cỡ con vật, cỡ chữ, tiếng kêu, vị trí điểm trỏ, tự ẩn khi toàn màn hình.

| Sân chơi | Bảng ở khay đồng hồ |
|---|---|
| ![Sân chơi](docs/san-choi.png) | ![Bảng ở khay đồng hồ](docs/menu.png) |

Cách dùng đầy đủ và mẹo quay video: [HUONG_DAN.md](HUONG_DAN.md).

## Nó làm gì với máy bạn
- Đọc vị trí và nút chuột để con vật phản ứng. Không đọc bàn phím, ngoài phím tắt Ctrl + Alt + M.
- Tạm thay con trỏ của Windows và trả lại khi thoát. `MousePalsCanh.exe` đứng canh để trả lại mũi tên nếu app bị tắt ngang. Lỡ mất mũi tên thì nhấn Win + R, dán `%LOCALAPPDATA%\Programs\MousePals\MousePalsCanh.exe` rồi Enter.
- App nằm trong `%LOCALAPPDATA%\Programs\MousePals`, cài đặt nằm ở thư mục `DuLieu` trong đó. Registry chỉ có mục để gỡ app và mục *Khởi động cùng Windows* nếu bạn bật.
- Chỉ kết nối mạng để cập nhật: lúc mở app và mỗi ngày một lần hỏi GitHub số phiên bản mới nhất, và tải bộ cài khi bạn bấm *Cập nhật*. Bộ cài phải khớp mã SHA-256 mà GitHub công bố thì mới được chạy. Không gửi thông tin gì về máy hay cách bạn dùng app. Tắt ở Cài đặt, mục *Tự xem có bản mới*.

## Tự build
Không cần Visual Studio, chỉ dùng trình biên dịch C# có sẵn trong Windows (.NET Framework 4.x).

```bat
Build.bat
ThuNghiem.bat
DongGoi.bat
```

`Build.bat` tạo `MousePals.exe`. `ThuNghiem.bat` chạy bộ kiểm tra, trong lúc đó đừng động vào chuột. `DongGoi.bat` tạo bộ cài `PhatHanh\MousePals-Setup.exe`, kèm `DogCat-Setup.exe` cho người đang dùng bản tên cũ.

## Nguồn và giấy phép
- Tác giả: ChuVanQuay. Mã nguồn: [MIT](LICENSE).
- Tiếng gâu: "[Dog barking mono](https://opengameart.org/content/dog-barking-mono)" của Brandon Morris, HaelDB gửi lên OpenGameArt, giấy phép CC0. Các tiếng còn lại do app tự tạo.

## English
MousePals turns your Windows mouse cursor into a small cat or dog. It walks and runs with the pointer, taps when you click, meows or barks when you change the volume, gets dizzy when you shake it, and falls asleep when you stop.

- **Run it:** download [MousePals-Setup.exe](https://github.com/naqdigitalwork-dot/MousePals/releases/latest/download/MousePals-Setup.exe), open it and click *Cài đặt* (Install). No admin rights needed. Windows 10 or 11, 64-bit. Only tested on Windows 11 so far. The interface is in Vietnamese.
- **Toggle:** Ctrl + Alt + M. **Quit:** right-click the tray icon and choose *Thoát*. **Uninstall:** Settings, Apps, Installed apps.
- **Unsigned:** SmartScreen may warn you on first launch. You can build it yourself with `Build.bat`, which only needs the C# compiler that ships with Windows.
- **Updates:** when a new version is out, the tray panel shows a *Cập nhật* (Update) button. This app used to be called DogCat: version 1.1.0 can update from inside the app, older versions need the new installer once. Your settings are kept.
- **Privacy:** it reads mouse position and buttons and registers one hotkey. It goes online only to ask GitHub for the latest version number (at launch and once a day, can be turned off) and to download the installer when you click Update.
- **Lost your arrow?** Press Win + R and run `%LOCALAPPDATA%\Programs\MousePals\MousePalsCanh.exe` to restore it.
- **Author:** ChuVanQuay. **License:** MIT. The bark is a CC0 recording by Brandon Morris.
