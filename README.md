# HIS – Hệ thống thông tin bệnh viện

ASP.NET Core MVC **.NET 11** + **PostgreSQL 19** (EF Core 11 / Npgsql 11), chạy bằng Docker giống các dự án HRM, ERP, DMS.

## Chạy nhanh (Docker)

1. Mở Docker Desktop.
2. Nhấp đúp **`run-his.cmd`**. Script `deploy-his.ps1` sẽ:
   - tạo file `.env` với mật khẩu PostgreSQL ngẫu nhiên (chỉ tạo lần đầu),
   - chọn cổng trống: web **8150**, PostgreSQL **5433** (nếu bị chiếm thì tăng dần),
   - `docker compose up -d --build`, chờ web sẵn sàng rồi mở trình duyệt,
   - ghi nhật ký vào `deploy.log`.
3. Đăng nhập `admin` / `Abc@123` rồi đổi mật khẩu.

Tham số: `run-his.cmd -Rebuild` (build lại không cache), `run-his.cmd -Reset` (xóa dữ liệu, tạo lại dữ liệu mẫu), `-NoBrowser`.

Container: `his-web` (cổng 8150 → 8080) và `his-db` (`postgres:19`, cổng 5433 → 5432). Dữ liệu nằm trong volume `his_pgdata`, khóa cookie trong `his_keys`.
Container khác tên với HRM / Healthcare nên chạy song song được.

## Chạy khi phát triển (không Docker)

```
cd src/HIS.Web
dotnet run
```
Cần PostgreSQL tại `localhost:5432`, user `his_app` / `His@Local2026` có quyền tạo database (sửa `ConnectionStrings:HisConnection` trong `appsettings.json`).
Khi khởi động, ứng dụng tự áp dụng EF Core Migrations và nạp dữ liệu mẫu nếu CSDL trống (`Database:SeedOnStartup`).

## Tài khoản mẫu (mật khẩu `Abc@123`)

| Tài khoản | Vai trò | Dùng để |
|---|---|---|
| admin | Quản trị | Toàn quyền, người dùng, danh mục |
| giamdoc | Ban giám đốc | Xem mọi phân hệ, báo cáo, nhật ký truy cập |
| tiepdon | Tiếp đón | Tiếp đón, hồ sơ bệnh nhân |
| bsnoi | Bác sĩ (khoa Khám bệnh) | Khám, chỉ định, kê đơn, nhập viện |
| bsnoitru, bsngoai | Bác sĩ nội trú | Phiếu điều trị, y lệnh, chuyển khoa, ra viện |
| dieuduong | Điều dưỡng | Sinh hiệu, phiếu chăm sóc, thủ thuật |
| xetnghiem | KTV xét nghiệm | Nhập / duyệt kết quả xét nghiệm |
| cdha | KTV / BS CĐHA | Kết quả X-quang, siêu âm, điện tim |
| duoc | Dược sĩ | Cấp phát, nhập / chuyển kho, kiểm kê, xuất hủy |
| thungan | Thu ngân | Thu trước, tạm ứng, quyết toán, hoàn ứng |
| giamdinh | Giám định BHYT | Lập lô XML 130 |

## Giao diện

Nút ☰ trên thanh tiêu đề (hoặc **Ctrl+B**) ẩn / hiện menu. Nút cấu hình cạnh tên người dùng cho phép:

- đặt menu ở **trái / phải / trên / dưới**;
- thu gọn menu còn biểu tượng (trái / phải), đóng mở từng nhóm, mở hoặc đóng tất cả, mỗi lần chỉ mở một nhóm;
- chọn bộ màu có sẵn hoặc tự chỉnh màu chủ đạo, nền menu, chữ menu, nền trang, chữ nội dung;
- chỉnh cỡ chữ, phông chữ; khôi phục mặc định.

Cấu hình lưu trong `localStorage` của trình duyệt, riêng theo từng tài khoản (không đồng bộ giữa các máy). Trên màn hình hẹp, menu luôn là ngăn kéo trái / phải. Mã nguồn: `Views/Shared/_Menu.cshtml`, `_UiSettings.cshtml`, `wwwroot/js/ui-settings.js`, `wwwroot/css/layout.css`.

## Phân hệ & nghiệp vụ

- **Tiếp đón**: tìm bệnh nhân cũ (họ tên, CCCD, SĐT, thẻ BHYT), kiểm tra thẻ BHYT 15 ký tự (mức hưởng theo ký tự thứ 3), hạn thẻ, đúng / không đúng tuyến, cấp cứu; cấp số thứ tự theo phòng khám; chặn tiếp đón trùng khi đang có lượt chưa kết thúc.
- **Khám bệnh**: sinh hiệu, bệnh sử, khám, ICD-10 (gợi ý), bệnh kèm; chỉ định CLS; kê đơn có **cảnh báo dị ứng / trùng hoạt chất / tương tác** (bác sĩ phải xác nhận, ghi nhật ký); kết thúc khám hoặc **nhập viện** (giữ nguyên MA_LK, chuyển MA_LOAI_KCB 03).
- **Cận lâm sàng**: danh sách chờ; người bệnh thu phí ngoại trú **phải đóng tiền trước** khi thực hiện; nhập kết quả theo chỉ số, tự gắn cờ cao / thấp / bất thường; duyệt kết quả; in phiếu.
- **Nội trú**: sơ đồ giường, xếp / đổi giường, chuyển khoa, phiếu điều trị, y lệnh thuốc (cấp phát ngay), ra viện → **tự tính ngày giường** theo lịch sử nằm giường (ngày ra − ngày vào + 1, mỗi ngày tính cho giường nằm cuối ngày).
- **Dược**: 3 kho (chính, ngoại trú, nội trú), tồn theo **lô – hạn dùng**, xuất **FEFO**, không xuất lô hết hạn, tồn khả dụng = tồn còn hạn − đơn chờ cấp; nhập NCC, chuyển kho, kiểm kê, xuất hủy, thẻ kho, cảnh báo cận hạn / dưới tồn tối thiểu. Đơn ngoại trú chỉ cấp sau khi hồ sơ đã thanh toán.
- **Viện phí**: bảng kê 01/BV theo nhóm (MA_NHOM), thu trước dịch vụ, tạm ứng, quyết toán (chốt số tiền từng dòng), hoàn ứng phần thừa, hủy phiếu, mở khóa hồ sơ (không cho mở nếu đã vào lô XML), sổ thu tiền, phiếu thu / chi có số tiền bằng chữ.
- **BHYT**: mức hưởng theo thẻ; không đúng tuyến nhân tỷ lệ cấu hình (nội trú 100%, ngoại trú 0%); cấp cứu coi như đúng tuyến; tổng chi phí BHYT một lần KCB < 15% lương cơ sở (2.530.000 đ → 379.500 đ) → BHYT trả 100%; tỷ lệ thanh toán từng thuốc (TYLE_TT_BH).
- **XML giám định**: lập lô GIAMDINHHS theo tháng quyết toán, mỗi hồ sơ gồm XML1–XML5 (base64), xem trước nội dung đã giải mã, tải file, gỡ lô.
- **Báo cáo**: doanh thu theo nhóm / khoa / đối tượng, hoạt động KCB (lượt, ngày điều trị bình quân, bệnh thường gặp, CLS), **nhật ký truy cập hồ sơ bệnh án**.
- **Danh mục**: khoa phòng, buồng, giường (gắn dịch vụ ngày giường), dịch vụ kỹ thuật + chỉ số xét nghiệm, thuốc, tương tác thuốc, nhà cung cấp, ICD-10, người dùng.

## Ký xác nhận, lịch sử sửa đổi, dữ liệu cá nhân

- **Ký xác nhận bệnh án:** bác sĩ / quản trị nhập lại mật khẩu để ký hồ sơ đã kết thúc khám hoặc ra viện. Nội dung chuyên môn bị khóa; thu ngân và cấp phát vẫn làm được. Hủy chữ ký cần lý do, chỉ người ký hoặc ban giám đốc / quản trị. Hệ thống cảnh báo nếu nội dung không còn khớp bản đã ký.
- **Đây không phải chữ ký số** có chứng thư CA; mã kiểm tra giúp phát hiện sửa dữ liệu nhưng không chống được người có toàn quyền CSDL.
- **Lịch sử sửa đổi:** mọi lần sửa / xóa dữ liệu bệnh án và thông tin bệnh nhân lưu giá trị cũ → mới.
- **Dữ liệu cá nhân:** ghi nhận đồng ý / rút đồng ý trên trang bệnh nhân (không chặn khám chữa bệnh); CCCD, điện thoại được che trong danh sách.
## Vận hành

- **Lịch hẹn, gọi số:** đặt hẹn theo phòng khám và khung giờ (giới hạn số lượt mỗi khung), tiếp đón trực tiếp từ lịch hẹn. Bác sĩ bấm "Gọi" ở trang Phòng khám; màn hình chờ `/Queue/Display` chỉ hiện số, không hiện tên, có thể bật đọc số bằng giọng của trình duyệt (cần giọng tiếng Việt trên máy). Màn hình cần đăng nhập bằng một tài khoản của hệ thống.
- **Phẫu thuật – thủ thuật:** lên lịch từ chỉ định nhóm thủ thuật (chống trùng phòng, trùng người), ekip, bắt đầu (kiểm tra đóng tiền), tường trình; hoàn thành ca thì chỉ định có kết quả. Cần phòng loại "Phòng mổ / thủ thuật".
- **Vật tư y tế:** khai báo trong danh mục thuốc với ô "Là vật tư y tế", dùng chung kho theo lô (FEFO); xuất cho người bệnh từ bệnh án thì tính phí (MA_NHOM 10), hoàn trả theo phiếu.
- **Hợp đồng thầu:** hàng nhập từ nhà cung cấp đang có hợp đồng hiệu lực cho mặt hàng đó không được vượt đơn giá và số lượng trúng thầu. Mặt hàng không có hợp đồng vẫn nhập tự do.
- **QR chuyển khoản:** trang viện phí hiện mã VietQR đúng số tiền còn phải thu. **Không tự đối soát** – thu ngân kiểm tra tiền đã về rồi mới lập phiếu thu. Chưa thử quét bằng ứng dụng ngân hàng thật.

### API máy xét nghiệm / PACS

Dành cho phần mềm trung gian; đây là API JSON, **không phải HL7 hay DICOM**, chưa thử với thiết bị thật. Bật bằng `His:IntegrationApiKey` (chuỗi ngẫu nhiên dài), gửi ở tiêu đề `X-Api-Key`, chỉ dùng qua HTTPS hoặc mạng nội bộ.

| Lời gọi | Nội dung |
|---|---|
| `GET /api/integration/orders?kind=lab` (hoặc `imaging`) | Chỉ định chờ kết quả (người bệnh thu phí đã đóng tiền) |
| `POST /api/integration/results` | `{"orderItemId":1,"results":[{"code":"CHOL","value":"6.1"}]}` hoặc `{"orderItemId":2,"resultText":"…","conclusion":"…","studyUrl":"https://…"}` |

Kết quả nhận về ở trạng thái chưa duyệt; kỹ thuật viên / bác sĩ kiểm tra và duyệt trên HIS.

## Cấu hình (`appsettings.json` → `His`)

| Khóa | Ý nghĩa | Mặc định |
|---|---|---|
| HospitalName / HospitalCode / Address / Phone | Thông tin in trên biểu mẫu, MA_CSKCB | Bệnh viện Đa khoa SiciX Demo / 79999 |
| BaseSalary | Lương cơ sở | 2.530.000 (NĐ 161/2026/NĐ-CP, từ 01/7/2026) |
| LowCostThresholdPct | Ngưỡng chi phí thấp (% lương cơ sở) | 15 |
| OffRouteInpatientRatePct / OffRouteOutpatientRatePct | Tỷ lệ hưởng khi không đúng tuyến | 100 / 0 |
| NearExpiryDays | Cảnh báo thuốc cận hạn | 90 |
| AppointmentSlotMinutes / AppointmentSlotCapacity | Độ dài khung giờ hẹn / số lượt mỗi phòng mỗi khung | 30 / 4 |
| BankBin / BankAccountNo / BankAccountName | Tài khoản nhận tiền cho VietQR (Docker: `HIS_BANK_BIN`, `HIS_BANK_ACCOUNT`, `HIS_BANK_ACCOUNT_NAME` trong `.env`) | trống = tắt |
| IntegrationApiKey | Khóa API tích hợp (Docker: `HIS_API_KEY`) | trống = tắt |

Trong Docker có thể ghi đè bằng biến môi trường, ví dụ `His__HospitalName`.

## Lưu ý trước khi dùng thật

- **XML 130**: danh sách trường là tập con thường dùng theo QĐ 130/QĐ-BYT (sửa đổi bởi QĐ 4750, 3176, 1931/QĐ-BYT). Một số mã (MA_DOITUONG_KCB, MA_DANTOC, MA_QUOCTICH, MA_KHUVUC…) đang để mặc định – **cần đối chiếu đặc tả kỹ thuật hiện hành của cổng giám định** trước khi gửi.
- **Giá dịch vụ, thuốc, danh mục ICD-10** trong dữ liệu mẫu chỉ để minh họa – nạp danh mục được phê duyệt của bệnh viện.
- **Quy tắc tuyến / mức hưởng / ngày giường** đã tham số hóa ở mức cơ bản; cần rà soát lại theo Luật BHYT sửa đổi và thông tư hướng dẫn hiện hành.
- CSDL quản lý bằng EF Core Migrations. CSDL do bản cũ tạo (`EnsureCreated`) được tự đánh dấu migration gốc rồi nâng cấp, giữ nguyên dữ liệu; nên sao lưu trước. Sau khi sửa entity: `dotnet ef migrations add <Tên> -o Data/Migrations`.
- Mọi khóa ngoại RESTRICT – hồ sơ y tế không xóa cứng; mọi thao tác ghi chạy trong transaction.

## Kiểm thử

`tests/smoke.py` (Python 3 + `requests`, `beautifulsoup4`) chạy toàn bộ luồng: thu phí ngoại trú → CLS (chặn khi chưa đóng tiền) → kê đơn → quyết toán → cấp phát; cảnh báo dị ứng / tương tác; BHYT nhập viện → xếp giường → tạm ứng → y lệnh → ra viện → hoàn ứng → mở khóa; lập lô XML; nhập / chuyển kho; duyệt 50+ trang và phân quyền.

```
python tests/smoke.py http://localhost:8150
```
Chạy trên CSDL mới (sau `run-his.cmd -Reset`).

## Cấu trúc

```
HIS/
├─ src/HIS.Web/
│  ├─ Models/Entities/Entities.cs     – thực thể, enum, vai trò
│  ├─ Data/HisDbContext.cs, DbSeeder.cs
│  ├─ Services/                       – nghiệp vụ (Reception, Clinical, Paraclinical, Pharmacy, Inpatient, Billing, BhytXml, BillingCalculator, Record, Operation)
│  ├─ Controllers/, Views/, ViewModels/
│  └─ Infrastructure/Helpers.cs       – định dạng, filter lỗi nghiệp vụ, transaction, số chứng từ, đọc số bằng chữ
├─ Dockerfile, docker-compose.yml
├─ deploy-his.ps1, run-his.cmd
└─ tests/smoke.py
```
