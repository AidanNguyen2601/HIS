# HIS – Hệ thống thông tin bệnh viện

ASP.NET Core MVC **.NET 11** + **PostgreSQL 19** (EF Core 11 / Npgsql 11), chạy bằng Docker giống các dự án HRM, ERP, DMS.

## Chạy nhanh (Docker)

1. Mở Docker Desktop.
2. Nhấp đúp **`run-his.cmd`**. Script `deploy-his.ps1` sẽ:
   - tạo file `.env` với mật khẩu PostgreSQL ngẫu nhiên: tài khoản quản trị và tài khoản riêng của ứng dụng (chỉ tạo lần đầu),
   - chọn cổng trống: web **8150**, PostgreSQL **5433** (nếu bị chiếm thì tăng dần),
   - `docker compose up -d --build`, chờ web sẵn sàng rồi mở trình duyệt,
   - ghi nhật ký vào `deploy.log`.
3. Đăng nhập `admin` / `Abc@123`; hệ thống **bắt đổi mật khẩu ngay** (tối thiểu 8 ký tự, có chữ và số). Làm việc này trước khi cho người khác truy cập: ai biết mật khẩu mẫu đều chiếm được tài khoản chưa đổi.

Tham số: `run-his.cmd -Rebuild` (build lại không cache), `run-his.cmd -Reset` (xóa dữ liệu, tạo lại dữ liệu mẫu), `-NoBrowser`.

Container: `his-web` (cổng 8150 → 8080), `his-db` (`postgres:19`, cổng 5433 → 5432), `his-db-setup` (chạy một lần khi khởi động rồi thoát) và `his-backup`. Dữ liệu nằm trong volume `his_pgdata`, khóa cookie trong `his_keys`.
Cả hai cổng **mặc định chỉ mở cho chính máy chủ** (`127.0.0.1`); xem mục HTTPS để cho máy khác truy cập.
Container khác tên với HRM / Healthcare nên chạy song song được.

## Chạy khi phát triển (không Docker)

```
cd src/HIS.Web
dotnet run
```
Cần PostgreSQL tại `localhost:5432`, user `his_app` / `His@Local2026` có quyền tạo database (sửa `ConnectionStrings:HisConnection` trong `appsettings.json`).
Khi khởi động, ứng dụng tự áp dụng EF Core Migrations và nạp dữ liệu mẫu nếu CSDL trống (`Database:SeedOnStartup`).

## Tài khoản mẫu (mật khẩu `Abc@123`)

Dữ liệu mẫu chỉ để dùng thử. Trước khi dùng thật: đổi mật khẩu hoặc khóa **mọi** tài khoản mẫu. Khi trình diễn muốn giữ nguyên mật khẩu mẫu, thêm vào `.env`: `HIS_REQUIRE_PASSWORD_CHANGE=false`, `HIS_SHOW_DEMO_ACCOUNTS=true`.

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

## Dữ liệu phát sinh mẫu

Sau khi hệ thống đã chạy, nạp hồ sơ giả cho mọi nghiệp vụ (ngoại trú, cận lâm sàng, nội trú, phẫu thuật, dược, viện phí, BHYT, lịch hẹn, gọi số, ký bệnh án):

```
docker exec his-web dotnet HIS.Web.dll seed-demo
```

- Chỉ chạy khi CSDL **chưa có hồ sơ khám nào**, hoặc để bổ sung các phần mới cho dữ liệu mẫu đã nạp trước đó (mỗi phần một lần); hỏng giữa chừng thì không lưu gì.
- Cổng người bệnh: thêm `HIS_PORTAL_ENABLED=true` vào `.env`; lệnh in ra mã bệnh nhân, mật khẩu mẫu và một mã kích hoạt để thử.
- **Không dùng trên hệ thống thật**: hồ sơ bệnh án không xóa được. Muốn bỏ phải khôi phục bản sao lưu hoặc `run-his.cmd -Reset`.
- Người bệnh, số thẻ BHYT, số điện thoại, hợp đồng thầu đều là giả; chữ ký bệnh án do trình nạp tạo, không qua nhập mật khẩu.
- Ngày tháng tính lùi từ ngày nạp; màn hình chờ, lịch mổ, lịch hẹn chỉ "đúng hôm nay" trong ngày nạp.

## Lưới dữ liệu và trang yêu thích

- **Cột:** ở các bảng danh sách, nút "Cột" cho ẩn / hiện, đặt độ rộng, đổi vị trí; kéo tiêu đề để đổi chỗ, kéo mép tiêu đề để đổi độ rộng; "Khôi phục mặc định" để trả lại.
- **Sắp xếp:** bấm tiêu đề cột: tăng dần → giảm dần → thứ tự ban đầu.
- **Lọc theo cột:** nút "Lọc" mở một hàng ô lọc. Danh sách ngắn lọc ngay khi gõ, không phân biệt dấu. Danh sách phân trang tại máy chủ lọc khi bấm Enter, cũng không phân biệt dấu (cần extension `unaccent` của PostgreSQL, ứng dụng tự tạo khi chạy migration); ngày gõ `dd/MM/yyyy`, `MM/yyyy` hoặc `yyyy`; ngày và số đặt được `>`, `>=`, `<`, `<=`.
- **Xuất Excel:** xuất các cột đang hiện của mọi dòng khớp bộ lọc (tối đa 10.000 dòng), mỗi lần xuất ghi nhật ký. Mặc định chỉ Quản trị, Ban giám đốc, Dược sĩ, Thu ngân và Giám định BHYT thấy nút xuất; đổi bằng `HIS_EXPORT_ROLES` trong `.env` (tên vai trò tiếng Anh, cách nhau bằng dấu phẩy: `Admin`, `Director`, `Receptionist`, `Doctor`, `Nurse`, `LabTech`, `ImagingTech`, `Pharmacist`, `Cashier`, `Insurance`). Quyền này chỉ áp cho tệp Excel: ai xem được danh sách thì vẫn in được.
- **Phân trang:** người dùng chọn 10 / 25 / 50 / 100 / Tất cả hoặc nhập số khác. Danh sách dài (hồ sơ bệnh nhân, ICD-10, phiếu kho, nhật ký, viện phí, sổ thu tiền, cận lâm sàng, ca thu ngân, lưu trữ, giám định, xuất toán, cảnh báo, kho máu, kháng sinh đã duyệt) phân trang tại máy chủ, tối đa 200 dòng mỗi trang; dòng tổng cộng tính trên mọi dòng khớp bộ lọc. Danh sách ngắn mặc định 25 dòng, phân trang trên trình duyệt. Cột đang ẩn thì không in.
- **Yêu thích:** ngôi sao cạnh mục menu hoặc cạnh tên trang.
- Cài đặt lưu trong CSDL theo từng tài khoản (bảng `UserPreferences`). Cấu hình màu sắc, vị trí menu vẫn lưu trên trình duyệt như trước.
- Thêm lưới cho bảng mới: đặt `data-grid="tên-riêng"` lên `<table>` có một dòng tiêu đề (`wwwroot/js/grid.js`). Bảng nhập liệu, mẫu in, bảng nhiều tầng tiêu đề không dùng. Danh sách có thể dài thì khai báo cột trong `Infrastructure/Grids.cs` (số cột là vị trí trên màn hình) và gọi `ApplyAsync` trong controller.

## Ngôn ngữ (Việt / Anh)

Bấm lá cờ trên thanh trên cùng, ở trang đăng nhập hoặc cổng người bệnh. Lựa chọn được nhớ theo trình duyệt (cookie `HIS.Lang`), mặc định là tiếng Việt.

- Chỉ chữ của giao diện được dịch. Dữ liệu người bệnh, danh mục, nội dung bệnh án giữ nguyên như đã nhập; định dạng ngày và số không đổi.
- Phiếu in (đơn thuốc, chỉ định, kết quả, bảng kê, phiếu thu, tóm tắt bệnh án, phiếu kho), số tiền bằng chữ, XML BHYT và FHIR luôn là tiếng Việt.
- Nhật ký và lịch sử sửa đổi lưu tiếng Việt, chỉ dịch nhãn lúc hiển thị.
- Thêm chuỗi mới: trong view hoặc mã dùng `L("Câu tiếng Việt")` (có chỗ điền: `L("Đã lưu {0}.", tên)`), rồi thêm bản tiếng Anh vào `src/HIS.Web/Localization/en.json`. Kiểm thử sẽ báo chuỗi còn thiếu.
- Không bọc `L(...)` quanh giá trị gửi lên máy chủ (`value="..."`) hoặc ghi xuống CSDL.

## Trang hướng dẫn

Mục **Hướng dẫn** ở cuối menu (`/Help`) gồm kịch bản nghiệp vụ theo luồng (mỗi bước có link tới trang liên quan, theo quyền của người xem) và sổ tay kèm ảnh chụp màn hình, cả tiếng Việt và tiếng Anh.

- Nội dung: `src/HIS.Web/Services/Help/`. Đổi quy tắc nghiệp vụ thì sửa cả ở đây.
- Ảnh: `src/HIS.Web/wwwroot/help/{vi,en}/`, chụp từ dữ liệu giả; giao diện đổi nhiều thì chụp lại. Ảnh là tệp tĩnh nên **xem được mà không cần đăng nhập**: không bao giờ chụp từ dữ liệu người bệnh thật.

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

## Bổ sung: danh mục, biểu mẫu, y lệnh, dược, thu ngân, lưu trữ

- **Nạp danh mục** (`/CatalogImport`): dịch vụ, thuốc – vật tư, ICD-10, ICD-9 CM từ `.xlsx` (trang đầu) hoặc `.csv` UTF-8 theo tệp mẫu. Xem trước; còn một dòng lỗi thì không nạp gì. `effective_date` trong tương lai thì giá chờ, ứng dụng kiểm tra mỗi giờ và áp khi tới ngày.
- **Biểu mẫu bệnh án:** chăm sóc, hội chẩn, khám trước gây mê, cam đoan, chuyển viện, nghỉ hưởng BHXH, chứng sinh, báo tử, ADR và các phiếu chuyên khoa. Một phần được trình bày theo mẫu của Bộ Y tế, xem mục "Mẫu giấy và báo cáo theo văn bản Bộ Y tế".
- **Thực hiện y lệnh:** điều dưỡng quét vòng tay (QR mã bệnh nhân), không ghi quá số đã cấp.
- **Dược:** khoa dự trù, cấp theo lô (FEFO), hoàn trả; báo cáo nhập – xuất – tồn; sổ thuốc kiểm soát đặc biệt.
- **Thu ngân:** mở / chốt ca, đối chiếu chuyển khoản và thẻ thủ công, ghi số hóa đơn đã phát hành ở phần mềm khác.
- **Giám định:** kiểm tra trước khi lập lô, sổ xuất toán.
- **Kế hoạch tổng hợp:** lưu trữ và cho mượn bệnh án, gộp hồ sơ trùng (không hoàn tác), tổng hợp theo chương ICD-10.
- **Tiếp đón:** quét mã QR trên CCCD gắn chip để điền sẵn thông tin.

**Chưa làm** (cần tài khoản, đặc tả hoặc thiết bị của bên thứ ba): tra cứu thẻ BHYT trên cổng BHXH, gửi XML lên cổng giám định, các bảng XML6–XML15, liên thông đơn thuốc quốc gia, phát hành hóa đơn điện tử, ký số bằng USB token / ký số từ xa, đọc chip CCCD / VNeID, khám từ xa (telemedicine).

## Mẫu giấy và báo cáo theo văn bản Bộ Y tế

Đơn vị chưa cung cấp mẫu đang dùng, nên các mẫu dưới đây dựng lại từ bản công bố công khai. **Cần đối chiếu với văn bản gốc và mẫu đơn vị trước khi in giấy có giá trị pháp lý.**

| Nội dung | Căn cứ | Nguồn đã dùng |
|---|---|---|
| Giấy ra viện, tóm tắt hồ sơ bệnh án, giấy báo tử, giấy nghỉ ốm | TT 25/2025/TT-BYT, Phụ lục II (mẫu 02, 03, 05, 07) | [bản PDF trên ebh.vn](https://ebh.vn/Download/vanbanphapquy/thong-tu-25-2025-tt-byt.pdf) |
| Phiếu cam đoan, biên bản hội chẩn | TT 32/2023/TT-BYT, Phụ lục XXIX | [bản PDF](https://storage-vnportal.vnpt.vn/sla-ubnd/4772/vanban/29.-phu-luc-xix.-mau-giay-phieu.pdf) |
| Giấy chuyển tuyến | TT 01/2025/TT-BYT, Phụ lục VI | [luatvietnam.vn](https://luatvietnam.vn/bieu-mau/mau-giay-chuyen-tuyen-kham-chua-benh-bhyt-571-94072-article.html) |
| Giấy chứng sinh | TT 22/2025/TT-BYT | [hoatieu.vn](https://hoatieu.vn/bieu-mau/mau-giay-chung-sinh-moi-va-cach-ghi-mau-01-234397) (chỉ đối chiếu được nguồn thứ cấp) |
| Biểu 14/BCT – tình hình bệnh tật, tử vong (`/Reports/Bieu14`) | TT 23/2025/TT-BYT, Phụ lục V | [datafiles.chinhphu.vn](https://datafiles.chinhphu.vn/cpp/files/vbpq/2025/7/2_phulucv.signed.pdf) |

- Phần "cơ quan chủ quản" trên giấy lấy từ `His:Authority`.
- Biểu 14: nhóm bệnh ở `Data/Reference/bieu14.tsv`. Hai nhóm trong văn bản gốc có khoảng mã ICD chồng nhau (A49, H54) được giữ nguyên như văn bản.
- Các phiếu còn lại (chăm sóc, tiền mê, ADR, phiếu chuyên khoa) là mẫu của hệ thống.

## Kiosk lấy số, đặt lịch, nhắc lịch

Ba tính năng mặc định tắt; thêm vào `.env` rồi chạy lại.

| Tính năng | Khóa `.env` | Địa chỉ |
|---|---|---|
| Kiosk lấy số ở sảnh (số thường / ưu tiên; nhận lịch hẹn bằng mã + số điện thoại) | `HIS_KIOSK_ENABLED=true` | `/Kiosk` (không cần đăng nhập); quầy gọi số ở `/Ticket` |
| Đặt lịch khám trực tuyến | `HIS_BOOKING_ENABLED=true` | `/Booking` (không cần đăng nhập) |
| Nhắc lịch hẹn trước 24 giờ | `HIS_SMS_REMINDERS=true` và `HIS_SMS_WEBHOOK_URL` | chạy nền, chỉ gửi từ 7 đến 20 giờ |

Đặt lịch **không xác minh số điện thoại** (không có OTP): chỉ giới hạn tần suất, số lịch mở mỗi số và một ô bẫy chương trình tự động. Đưa ra Internet cần HTTPS và nên có thêm lớp chống spam. Tin Zalo đi qua cùng webhook với SMS, do dịch vụ trung gian của đơn vị chuyển tiếp; chưa thử với nhà cung cấp thật.

## Xét nghiệm: nhãn ống và máy phân tích

- Ở màn hình nhập kết quả có nút in **nhãn mã vạch Code 128**; mã là số phiếu chỉ định.
- Nhận kết quả từ máy qua **HL7 v2 (MLLP, cổng 2575)** hoặc **ASTM (TCP, cổng 2576)**, mặc định tắt:

```
docker compose -f docker-compose.yml -f docker-compose.analyzers.yml up -d
```

- Cần `HIS_ANALYZER_IPS` (danh sách địa chỉ được phép) trong `.env`; cổng chỉ mở cho máy chủ trừ khi đặt `HIS_ANALYZER_BIND`.
- Máy phải gửi lại đúng mã mẫu và mã chỉ số trùng với danh mục. Kết quả luôn ở trạng thái **chưa duyệt**.
- Hai giao thức không có xác thực, không mã hóa: chỉ dùng trong mạng tách riêng. **Mới thử bằng bản tin mô phỏng, chưa thử với máy thật.**

## Chẩn đoán hình ảnh: PACS và worklist

```
docker compose -f docker-compose.yml -f docker-compose.pacs.yml up -d
```

- Thêm `HIS_PACS_PASSWORD` vào `.env` trước. Lệnh chạy thêm máy chủ Orthanc (`his-pacs`): giao diện xem ảnh `http://127.0.0.1:8042` (tài khoản `his`), cổng DICOM 4242 (`HIS_PACS_BIND` để máy chụp trong mạng nội bộ kết nối được).
- HIS ghi **DICOM Modality Worklist** cho các chỉ định đang chờ; màn hình kết quả có liên kết mở ảnh theo số Accession.
- Ảnh nằm trong volume `his_pacs`, **không nằm trong bản sao lưu của `his-backup`**: phải sao lưu riêng.
- Đã thử truy vấn worklist với Orthanc, **chưa thử với máy chụp thật**.
- `run-his.cmd` chỉ chạy `docker-compose.yml`. Sau mỗi lần chạy lại `run-his.cmd`, chạy lại lệnh trên nếu đang dùng PACS hoặc máy xét nghiệm.

## Chuyên khoa

| Trang | Nội dung | Vai trò |
|---|---|---|
| Tiêm chủng (`/Vaccination`) | khám sàng lọc trong ngày → tiêm → theo dõi phản ứng, hẹn mũi sau, giấy chứng nhận | bác sĩ, điều dưỡng, ban giám đốc, quản trị |
| Truyền máu (`/Blood`, nút "Truyền máu" trên bệnh án) | kho túi máu, nhóm máu, chặn không hòa hợp ABO/Rh, bắt buộc phản ứng chéo với chế phẩm có hồng cầu, hai người đối chiếu | bác sĩ, điều dưỡng, KTV xét nghiệm, ban giám đốc, quản trị |
| Quản lý kháng sinh (`/Antibiotic`) | kháng sinh nhóm 1 phải ghi lý do và được người khác duyệt trước khi cấp; báo cáo số ngày điều trị (DOT) | quản trị, ban giám đốc, bác sĩ, dược sĩ |
| Thiết bị (`/Equipment`) | danh mục, bảo dưỡng, hiệu chuẩn, hỏng / sửa / thanh lý, nhắc hạn | ban giám đốc, quản trị |
| Biểu mẫu chuyên khoa | khám thai, chuyển dạ, khám nhi, y học cổ truyền, răng hàm mặt, dinh dưỡng, giám sát nhiễm khuẩn, tư vấn từ xa | theo bệnh án |

- Phân nhóm kháng sinh khai ở danh mục thuốc. Người bệnh cấp cứu được cấp trước, duyệt sau.
- Đây là chức năng **mức cơ bản**, không thay cho phần mềm chuyên ngành (quản lý ngân hàng máu, tiêm chủng quốc gia…). Không liên thông với hệ thống tiêm chủng quốc gia. Biểu "tư vấn từ xa" chỉ là phiếu ghi chép, không có cuộc gọi video.

## Ký số của đơn vị

Đặt tệp chứng thư PKCS#12 vào `certs/` (thư mục này không đưa lên git), thêm vào `.env` rồi chạy lại:

```
HIS_SIGNING_PFX=/app/certs/donvi.pfx
HIS_SIGNING_PASSWORD=...
```

Khi có cấu hình, chữ ký xác nhận bệnh án và tệp XML giám định được ký thêm bằng khóa của **đơn vị** (không phải của từng bác sĩ). Người quản trị máy chủ đọc được tệp và mật khẩu này.

## Ký xác nhận, lịch sử sửa đổi, dữ liệu cá nhân

- **Ký xác nhận bệnh án:** bác sĩ / quản trị nhập lại mật khẩu để ký hồ sơ đã kết thúc khám hoặc ra viện. Nội dung chuyên môn bị khóa; thu ngân và cấp phát vẫn làm được. Hủy chữ ký cần lý do, chỉ người ký hoặc ban giám đốc / quản trị. Hệ thống cảnh báo nếu nội dung không còn khớp bản đã ký.
- Chưa cấu hình ký số thì đây **không phải chữ ký số** có chứng thư CA; mã kiểm tra giúp phát hiện sửa dữ liệu nhưng không chống được người có toàn quyền CSDL.
- **Lịch sử sửa đổi:** mọi lần sửa / xóa dữ liệu bệnh án và thông tin bệnh nhân lưu giá trị cũ → mới.
- **Dữ liệu cá nhân:** ghi nhận đồng ý / rút đồng ý trên trang bệnh nhân (không chặn khám chữa bệnh); CCCD, điện thoại được che trong danh sách.
## Vận hành

- **Lịch hẹn, gọi số:** đặt hẹn theo phòng khám và khung giờ (giới hạn số lượt mỗi khung), tiếp đón trực tiếp từ lịch hẹn. Bác sĩ bấm "Gọi" ở trang Phòng khám; màn hình chờ `/Queue/Display` chỉ hiện số, không hiện tên, có thể bật đọc số bằng giọng của trình duyệt (cần giọng tiếng Việt trên máy). Màn hình cần đăng nhập bằng một tài khoản của hệ thống.
- **Phẫu thuật – thủ thuật:** lên lịch từ chỉ định nhóm thủ thuật (chống trùng phòng, trùng người), ekip, bắt đầu (kiểm tra đóng tiền), tường trình; hoàn thành ca thì chỉ định có kết quả. Cần phòng loại "Phòng mổ / thủ thuật".
- **Vật tư y tế:** khai báo trong danh mục thuốc với ô "Là vật tư y tế", dùng chung kho theo lô (FEFO); xuất cho người bệnh từ bệnh án thì tính phí (MA_NHOM 10), hoàn trả theo phiếu.
- **Hợp đồng thầu:** hàng nhập từ nhà cung cấp đang có hợp đồng hiệu lực cho mặt hàng đó không được vượt đơn giá và số lượng trúng thầu. Mặt hàng không có hợp đồng vẫn nhập tự do.
- **QR chuyển khoản:** trang viện phí hiện mã VietQR đúng số tiền còn phải thu. **Không tự đối soát** – thu ngân kiểm tra tiền đã về rồi mới lập phiếu thu. Chưa thử quét bằng ứng dụng ngân hàng thật.

### API máy xét nghiệm / PACS

Dành cho phần mềm trung gian; đây là API JSON, chưa thử với thiết bị thật. Bật bằng `His:IntegrationApiKey` (chuỗi ngẫu nhiên dài), gửi ở tiêu đề `X-Api-Key`, chỉ dùng qua HTTPS hoặc mạng nội bộ.

| Lời gọi | Nội dung |
|---|---|
| `GET /api/integration/orders?kind=lab` (hoặc `imaging`) | Chỉ định chờ kết quả (người bệnh thu phí đã đóng tiền) |
| `POST /api/integration/results` | `{"orderItemId":1,"results":[{"code":"CHOL","value":"6.1"}]}` hoặc `{"orderItemId":2,"resultText":"…","conclusion":"…","studyUrl":"https://…"}` |

Kết quả nhận về ở trạng thái chưa duyệt; kỹ thuật viên / bác sĩ kiểm tra và duyệt trên HIS. Kết nối trực tiếp với máy xét nghiệm (HL7, ASTM) và máy chụp (DICOM) xem hai mục riêng ở trên.

## An toàn dữ liệu và vận hành

### Đăng nhập

- Sai 5 lần liên tiếp thì khóa tạm 15 phút; giới hạn 30 lần đăng nhập mỗi phút theo địa chỉ IP. Quản trị mở khóa sớm bằng cách mở tài khoản và bấm Lưu.
- Mật khẩu yếu, mật khẩu mẫu hoặc do quản trị đặt phải đổi ngay sau khi đăng nhập.
- Khóa tài khoản, đổi vai trò / khoa / mật khẩu thì phiên đang mở hết hiệu lực ngay.
- Nhập sai mật khẩu khi ký, hủy chữ ký bệnh án hoặc đổi mật khẩu tính chung vào bộ đếm trên; đến giới hạn thì tài khoản bị khóa và **mọi phiên của tài khoản đó bị đăng xuất**.
- Phiên hết hạn khi không thao tác 30 phút (`HIS_IDLE_TIMEOUT_MINUTES`; thực tế có thể sớm hơn vài phút) hoặc khi đóng trình duyệt. Không còn "Ghi nhớ đăng nhập". Riêng màn hình đang tự tải lại (màn hình gọi số, phòng khám, danh sách cận lâm sàng đang chờ) vẫn giữ phiên: **rời máy phải đăng xuất hoặc khóa máy**.

- **Xác thực 2 lớp** (TOTP): mỗi người bật ở menu tài khoản; quản trị gỡ khi mất điện thoại.
  - **Bắt buộc theo vai trò:** đặt `HIS_2FA_ROLES=Admin,Director` (hoặc `*` cho mọi vai trò) trong `.env`; mặc định không bắt buộc. Người thuộc vai trò đó phải bật xong mới dùng được hệ thống và không tự tắt được.
  - **Khóa bí mật được mã hóa** trong CSDL; khóa giải mã nằm ở volume `his_keys`, không nằm trong bản sao lưu CSDL. Khóa cũ lưu dạng rõ được mã hóa khi ứng dụng khởi động.
  - **Mất volume `his_keys`** (đổi máy chủ, `run-his.cmd -Reset` rồi khôi phục bản sao lưu) thì người đã bật không đăng nhập được: quản trị gỡ và họ bật lại. Sao lưu volume này cùng nơi an toàn. Nếu chính quản trị cũng bị khóa, gỡ bằng lệnh sau (thay `admin` nếu cần):

```
docker exec his-db psql -U his_app -d his_db -c "UPDATE \"Users\" SET \"TotpSecret\" = NULL WHERE \"Username\" = 'admin';"
```

### Tài khoản CSDL

Ứng dụng kết nối bằng `his_web`: sở hữu CSDL HIS (để tự chạy migration) nhưng không phải superuser. `his_app` là tài khoản quản trị, chỉ dùng cho sao lưu, khôi phục. `ops/db-app-role.sql` tạo và cập nhật `his_web` ở mỗi lần `docker compose up`, nên cài đặt đã có dữ liệu cũng được chuyển sang tự động; đổi mật khẩu ứng dụng bằng cách sửa `HIS_DB_APP_PASSWORD` rồi chạy lại. Chạy `docker compose` trực tiếp (không qua `run-his.cmd`) thì phải tự thêm `HIS_DB_APP_PASSWORD` vào `.env`.

### Phân quyền theo khoa

Bác sĩ, điều dưỡng chỉ mở được bệnh án khi: là bác sĩ điều trị, hồ sơ thuộc khoa hoặc phòng khám của khoa mình, khoa mình thực hiện dịch vụ được chỉ định, hoặc có tên trong ekip mổ. Ngoài phạm vi đó có **truy cập khẩn cấp** (ghi lý do, hiệu lực 12 giờ, vào nhật ký – cần người rà soát định kỳ). Người chưa được gán khoa bị coi là ngoài phạm vi.

Các danh sách (phòng khám, nội trú, hồ sơ bệnh nhân) ẩn chẩn đoán của khoa khác nhưng vẫn hiện tên. Tiếp đón, thu ngân, dược sĩ, kỹ thuật viên, giám định và ban giám đốc không bị giới hạn theo khoa. Tắt bằng `HIS_DEPARTMENT_ACCESS=false`.

### Nhiều người cùng thao tác

Lưu đè lên dòng vừa bị người khác sửa thì bị từ chối (tồn kho, hồ sơ, đơn thuốc, chi phí, phiếu thu…); cấp số chứng từ và số thứ tự được xếp hàng. Phần khám bệnh: nếu người khác vừa lưu, hệ thống giữ nội dung đang nhập và hiện bản đang lưu để gộp. Các màn hình nhập liệu khác (danh mục, thông tin bệnh nhân) vẫn theo nguyên tắc người lưu sau ghi đè.

### Sao lưu và khôi phục

Container `his-backup` sao lưu mỗi ngày vào thư mục `backups/`, giữ 14 ngày (`HIS_BACKUP_KEEP_DAYS`).

```
docker exec his-backup bash /backup.sh once                  # sao lưu ngay
.\restore-his.ps1 -File backups\his_....dump                 # khôi phục thử vào CSDL tạm, không đụng dữ liệu thật
.\restore-his.ps1 -File backups\his_....dump -Apply          # thay CSDL đang dùng (hỏi xác nhận, tự sao lưu trước)
```

- Bản sao lưu **chứa toàn bộ bệnh án**. Đặt `HIS_BACKUP_PASSPHRASE` trong `.env` để mã hóa AES-256 (tệp `.dump.gpg`; `restore-his.ps1` tự giải mã). **Cất mật khẩu ở nơi khác máy chủ: mất mật khẩu là mất bản sao lưu.** Bản cũ chưa mã hóa vẫn nằm đó cho tới khi hết hạn giữ.
- Bản nằm cùng máy **không cứu được khi hỏng ổ đĩa**: đặt `HIS_BACKUP_COPY_DIR` (ổ khác hoặc thư mục chia sẻ mà Docker truy cập được) để chép thêm một bản.
- Quá 26 giờ không sao lưu được thì `docker ps` hiện `his-backup` là `unhealthy`; cấu hình "Cảnh báo sự cố" để nhận thêm email / tin nhắn.
- Nên khôi phục thử định kỳ. `run-his.cmd -Reset` xóa CSDL nhưng không xóa `backups/`.

### Theo dõi

- `GET /health` (không cần đăng nhập) trả `Healthy` khi ứng dụng kết nối được CSDL. Docker kiểm tra địa chỉ này; xem bằng `docker ps`. Docker **chỉ đánh dấu** `unhealthy`, không tự khởi động lại.
- Nhật ký mỗi container giới hạn 5 tệp × 10 MB.
- CI (`.github/workflows/ci.yml`): chạy kiểm thử trên PostgreSQL 19 và build image mỗi lần push / pull request.
- Ứng dụng giữ tối đa 60 kết nối CSDL (`Maximum Pool Size` trong `docker-compose.yml`), chừa chỗ cho sao lưu và quản trị trong giới hạn 100 của PostgreSQL.

### Sức tải đã đo

Đo ngày 13/12/2026 trên một máy 6 luồng chạy cả ứng dụng, PostgreSQL và công cụ phát tải, với khoảng 312.000 lượt khám, 1 triệu dòng chi phí và 1 triệu dòng nhật ký (nhân bản từ dữ liệu mẫu, nên phân bố không giống bệnh viện thật):

| Tải | Lượt mỗi giây | 95% số lượt xong trong |
|---|---|---|
| 20 người, mỗi người 2 giây một thao tác | 9 | 0,3 giây |
| 100 người, mỗi người 3 giây một thao tác | 31 | 0,6 giây |
| 50 người thao tác liên tục | 131 | 1 giây |

Phép đo chỉ gồm thao tác xem (danh sách, lọc, báo cáo), chưa gồm nhập liệu đồng thời.

### Cảnh báo sự cố qua email / tin nhắn

Trang `/Alerts` (ban giám đốc / quản trị) liệt kê sự kiện và cho gửi thử. Sự kiện: sao lưu lỗi hoặc quá 26 giờ, ổ đĩa còn dưới 10%, tài khoản bị khóa do sai mật khẩu, dùng quyền truy cập khẩn cấp bệnh án, thiết bị đến hạn bảo dưỡng / hiệu chuẩn. Mỗi loại cùng đối tượng chỉ báo một lần trong 24 giờ. Nội dung **không chứa dữ liệu người bệnh** (có thể chứa tên đăng nhập của nhân viên).

```
HIS_SMTP_HOST=smtp.example.vn
HIS_SMTP_PORT=587
HIS_SMTP_USER=...
HIS_SMTP_PASSWORD=...
HIS_SMTP_FROM=his@example.vn
HIS_ALERT_EMAILS=it@example.vn,truc@example.vn

HIS_SMS_WEBHOOK_URL=https://...     # nhận POST {"to":"…","message":"…"}
HIS_SMS_API_KEY=...                 # gửi ở tiêu đề Authorization: Bearer
HIS_ALERT_PHONES=0900000000
```

- Chỉ hỗ trợ STARTTLS (cổng 587), chưa hỗ trợ TLS ngầm định cổng 465. SMS đi qua webhook của đơn vị hoặc nhà cung cấp; định dạng khác thì cần dịch vụ chuyển đổi.
- Ứng dụng hoặc máy chủ ngừng hẳn thì **không tự báo được**: cần giám sát `GET /health` từ máy khác.
- Chưa thử với máy chủ thư và cổng SMS thật.

### HTTPS và truy cập từ máy khác

Cổng HTTP mặc định chỉ mở cho chính máy chủ. Để máy trạm truy cập, thêm vào `.env` rồi chạy `run-his.cmd`:

```
COMPOSE_PROFILES=https
HIS_DOMAIN=his.benhvien.vn
HIS_TRUST_PROXY=true
```

`his-https` (Caddy) nhận cổng 443 / 80. Tên miền công khai được cấp chứng thư tự động; tên nội bộ dùng CA riêng của Caddy, phải cài chứng thư gốc (`docker cp his-https:/data/caddy/pki/authorities/local/root.crt .`) lên các máy trạm. `HIS_TRUST_PROXY=true` **chỉ an toàn khi cổng HTTP không mở ra mạng** (mặc định), nếu không người dùng có thể giả địa chỉ IP trong nhật ký và né giới hạn đăng nhập.

Mở cổng HTTP cho cả mạng (`HIS_WEB_BIND=0.0.0.0`) vẫn được nhưng mật khẩu và bệnh án đi dạng rõ; chỉ nên dùng khi thử nghiệm. PostgreSQL tương tự có `HIS_DB_BIND` (mặc định `127.0.0.1`).

## Phân tích, hỗ trợ lâm sàng, cổng người bệnh, FHIR, AI

**Cổng người bệnh, FHIR và AI mặc định tắt.** Trong Docker, bật bằng cách thêm khóa vào `.env` rồi chạy lại `run-his.cmd`.

### Phân tích điều hành (`/Dashboard`, giám đốc / quản trị)

Lượt khám, thực thu, công suất giường theo khoa, bệnh chính thường gặp, thời gian chờ khám và trả xét nghiệm (trung vị), theo 7 / 30 / 90 ngày.

### Cảnh báo lâm sàng (luôn bật)

- **NEWS2** (RCP 2017, thang SpO₂ số 1) từ sinh hiệu mới nhất, cảnh báo khi ≥ 5 điểm hoặc có thông số 3 điểm. Chỉ tính cho người từ 16 tuổi và khi đủ mạch, nhiệt độ, huyết áp, nhịp thở, SpO₂. **Không dùng cho phụ nữ mang thai** (hệ thống không tự nhận biết).
- **eGFR** (CKD-EPI 2021) từ creatinin đã duyệt trong 12 tháng, người từ 18 tuổi.
- **Thuốc theo chức năng thận:** chỉ có quy tắc cho metformin, ibuprofen, gliclazid. Không có cảnh báo **không** có nghĩa là thuốc an toàn.

- **Thai kỳ, trẻ em, người từ 65 tuổi:** một danh sách ngắn hoạt chất cần lưu ý, hiện khi kê đơn và trên bệnh án. Thai kỳ nhận biết qua chẩn đoán O, Z33–Z35 hoặc phiếu khám thai; không ghi thì không cảnh báo.
- **Kết quả xét nghiệm báo động:** glucose, kali, natri, huyết sắc tố, tiểu cầu, bạch cầu vượt ngưỡng (theo đơn vị của danh mục mẫu; đơn vị khác thì phải sửa ngưỡng).

Đây là quy tắc cố định để nhắc việc; hội đồng chuyên môn cần duyệt quy tắc và ngưỡng trước khi dùng thật (`Services/ClinicalDecision.cs`).

### Cổng người bệnh (`HIS_PORTAL_ENABLED=true`, địa chỉ `/Portal/Login`)

1. Tiếp đón / quản trị mở trang bệnh nhân, cấp **mã kích hoạt** (hiện một lần, hạn 7 ngày). Cần xác minh đúng người trước khi trao mã.
2. Người bệnh kích hoạt bằng mã bệnh nhân + ngày sinh + mã, đặt mật khẩu.
3. Xem lượt khám đã kết thúc, kết quả đã duyệt, đơn thuốc; đặt / hủy lịch hẹn.

Sai 5 lần thì khóa tạm 15 phút; giới hạn 20 lần đăng nhập mỗi phút theo địa chỉ IP. **Chỉ đưa ra ngoài mạng nội bộ sau khi có HTTPS.** Cổng **không ẩn kết quả nhạy cảm** (ví dụ HIV): mọi kết quả đã duyệt đều hiện. Sau reverse proxy cần cấu hình forwarded headers, nếu không giới hạn theo IP sẽ tính chung cho mọi người.

### FHIR R4 (`HIS_FHIR_API_KEY`, địa chỉ `/fhir`)

Chỉ đọc, một tập con: `metadata`, `Patient`, `Encounter`, `Condition`, `Observation`, `MedicationRequest`, `DiagnosticReport`, `Immunization`, `AllergyIntolerance`. Định danh người bệnh (mã bệnh án, CCCD, thẻ BHYT) theo URI của [VN Core](https://fhir.hl7.org.vn/core/StructureDefinition/vn-core-patient) bản nháp 0.10.0; **chỉ phần định danh**, không tuyên bố tuân thủ VN Core. Gửi khóa ở tiêu đề `X-Api-Key`; dữ liệu lâm sàng bắt buộc lọc theo `patient`; mỗi lần đọc đều ghi nhật ký. **Khóa này đọc được bệnh án của mọi bệnh nhân** – dùng chuỗi ngẫu nhiên dài, khác khóa tích hợp, chỉ qua HTTPS hoặc mạng nội bộ. Chưa kiểm tra bằng trình xác thực FHIR chính thức. **HL7 v2 chưa làm.**

### Trợ lý AI soạn nháp tóm tắt bệnh án (`HIS_AI_ENABLED=true`, `HIS_AI_API_KEY`)

Bác sĩ / giám đốc / quản trị xem trước đúng nội dung sẽ gửi rồi mới bấm gửi. Chỉ gửi được khi bệnh nhân đã đồng ý xử lý dữ liệu. Bản nháp không tự lưu vào bệnh án.

> **Dữ liệu lâm sàng được gửi ra dịch vụ bên ngoài (Anthropic).** Cần rà soát pháp lý về bảo vệ dữ liệu cá nhân (kể cả chuyển dữ liệu ra nước ngoài) và nội dung phiếu đồng ý trước khi bật. Việc bỏ định danh chỉ ở mức cố gắng: tên viết không dấu, viết tắt, tên gọi đứng một mình hoặc tên người khác trong bệnh sử có thể lọt. Người gửi phải đọc bản xem trước. Phần gọi API mới thử với máy chủ giả, **chưa thử với API thật**.

## Ứng dụng di động cho người bệnh (`mobile/`, Flutter)

Dùng cùng tài khoản và cùng quy tắc với cổng người bệnh, qua API `/api/patient` (chỉ chạy khi `HIS_PORTAL_ENABLED=true`):

- Kích hoạt bằng mã nhận ở quầy tiếp đón, đăng nhập, đổi mật khẩu, đăng xuất mọi thiết bị.
- Trang chủ: số chờ khám và số đang gọi, số tiếp đón hôm nay, số tiền còn phải trả, lịch hẹn sắp tới.
- Lượt khám đã kết thúc: chẩn đoán, lời dặn, kết quả đã duyệt, đơn thuốc.
- Lịch hẹn: đặt, hủy, lấy số tiếp đón trong ngày (cần `HIS_KIOSK_ENABLED`); đặt lịch không cần tài khoản (cần `HIS_BOOKING_ENABLED`).
- Viện phí: bảng kê, các lần nộp, mã VietQR khi còn phải trả (cần cấu hình tài khoản ngân hàng). App không tự xác nhận đã trả tiền.
- Thẻ BHYT, dị ứng, lịch sử tiêm chủng. Tiếng Việt và tiếng Anh.

Cần [Flutter](https://docs.flutter.dev/get-started/install) bản stable:

```
cd mobile
flutter test
flutter run                                                   # máy ảo Android, gọi máy chủ ở cổng 8150 của máy này
flutter build apk --release --dart-define=HIS_URL=https://his.benhvien.vn
```

**Trước khi phát cho người bệnh:**

- Máy chủ phải có HTTPS: bản phát hành không gọi được qua `http`.
- Tạo khóa ký riêng cho Android (đang ký bằng khóa debug), đổi mã ứng dụng `vn.his.his_patient`, tên và biểu tượng theo đơn vị.
- Bản iOS có sẵn mã nguồn nhưng chỉ build được trên máy Mac, chưa thử.
- Chưa có thông báo đẩy (cần dịch vụ như Firebase); nhắc lịch vẫn qua tin nhắn của máy chủ.
- Token đăng nhập có hạn 30 ngày; khóa tài khoản hoặc cấp lại mã ở quầy thì hết hiệu lực ngay.

## Cấu hình (`appsettings.json` → `His`)

| Khóa | Ý nghĩa | Mặc định |
|---|---|---|
| HospitalName / HospitalCode / Address / Phone | Thông tin in trên biểu mẫu, MA_CSKCB | Bệnh viện Đa khoa SiciX Demo / 79999 |
| BaseSalary | Lương cơ sở | 2.530.000 (NĐ 161/2026/NĐ-CP, từ 01/7/2026) |
| LowCostThresholdPct | Ngưỡng chi phí thấp (% lương cơ sở) | 15 |
| OffRouteInpatientRatePct / OffRouteOutpatientRatePct | Tỷ lệ hưởng khi không đúng tuyến | 100 / 0 |
| NearExpiryDays | Cảnh báo thuốc cận hạn | 90 |
| Authority | Cơ quan chủ quản in trên mẫu giấy | SỞ Y TẾ TP. HỒ CHÍ MINH |
| AppointmentSlotMinutes / AppointmentSlotCapacity | Độ dài khung giờ hẹn / số lượt mỗi phòng mỗi khung | 30 / 4 |
| VnPayTmnCode / VnPayHashSecret / VnPayUrl | Thu phí khám trực tuyến qua VNPay khi đặt lịch theo chuyên khoa (Docker: `HIS_VNPAY_TMN_CODE`, `HIS_VNPAY_HASH_SECRET`, `HIS_VNPAY_URL` trong `.env`). Địa chỉ IPN khai với VNPay: `https://<máy chủ>/Checkout/VnPayIpn` | trống = chỉ trả tại quầy |
| PaymentSimulator | Cổng thanh toán giả lập để chạy thử, không trừ tiền (Docker: `HIS_PAYMENT_SIMULATOR`); **không bật ở máy chủ thật** | tắt |
| BankBin / BankAccountNo / BankAccountName | Tài khoản nhận tiền cho VietQR (Docker: `HIS_BANK_BIN`, `HIS_BANK_ACCOUNT`, `HIS_BANK_ACCOUNT_NAME` trong `.env`) | trống = tắt |
| IntegrationApiKey | Khóa API tích hợp (Docker: `HIS_API_KEY`) | trống = tắt |
| PortalEnabled | Bật cổng người bệnh (Docker: `HIS_PORTAL_ENABLED`) | false |
| FhirApiKey | Khóa đọc FHIR (Docker: `HIS_FHIR_API_KEY`) | trống = tắt |

Mục `Ai` (riêng, ngoài `His`): `Enabled` (false; Docker: `HIS_AI_ENABLED`), `ApiKey` (Docker: `HIS_AI_API_KEY`; để trống thì SDK đọc `ANTHROPIC_API_KEY`), `Model` (`claude-opus-5-5`), `BaseUrl` (chỉ khi đi qua cổng trung gian).

Trong Docker có thể ghi đè bằng biến môi trường, ví dụ `His__HospitalName`.

## Lưu ý trước khi dùng thật

- **XML 130**: danh sách trường là tập con thường dùng theo QĐ 130/QĐ-BYT (sửa đổi bởi QĐ 4750, 3176, 1931/QĐ-BYT). Một số mã (MA_DOITUONG_KCB, MA_KHUVUC, MA_NGHE_NGHIEP…) đang để mặc định – **cần đối chiếu đặc tả kỹ thuật hiện hành của cổng giám định** trước khi gửi.
- **Dân tộc, quốc tịch:** MA_DANTOC lấy theo danh mục QĐ 121-TCTK/PPCĐ (mã 55 cho người nước ngoài), đối chiếu với [bộ mã VN Core FHIR](https://fhir.hl7.org.vn/core/CodeSystem/vn-ethnicity-cs), chưa đối chiếu với văn bản gốc. MA_QUOCTICH nhập tay trên hồ sơ người bệnh (000 = Việt Nam; hệ thống chỉ kiểm tra đủ 3 chữ số). Hồ sơ có dân tộc ngoài danh mục thì **không lập được lô XML** cho đến khi sửa. Người bệnh nhập trước bản này đều mang quốc tịch 000: cần rà soát người nước ngoài.
- **Giá dịch vụ, thuốc, danh mục ICD-10** trong dữ liệu mẫu chỉ để minh họa – nạp danh mục được phê duyệt của bệnh viện.
- **Quy tắc tuyến / mức hưởng / ngày giường** đã tham số hóa ở mức cơ bản; cần rà soát lại theo Luật BHYT sửa đổi và thông tư hướng dẫn hiện hành.
- CSDL quản lý bằng EF Core Migrations. CSDL do bản cũ tạo (`EnsureCreated`) được tự đánh dấu migration gốc rồi nâng cấp, giữ nguyên dữ liệu; nên sao lưu trước. Sau khi sửa entity: `dotnet ef migrations add <Tên> -o Data/Migrations`.
- Mọi khóa ngoại RESTRICT – hồ sơ y tế không xóa cứng; mọi thao tác ghi chạy trong transaction.

## Kiểm thử

`test-his.ps1` chạy bộ kiểm thử tự động (`tests/HIS.Tests`) trên một PostgreSQL tạm trong Docker:

```
powershell -ExecutionPolicy Bypass -File test-his.ps1
```

- Quy tắc nghiệp vụ: viện phí – BHYT, kho, cấp số song song, đăng nhập, phân quyền khoa, xác thực 2 lớp, cảnh báo, biểu mẫu, máy xét nghiệm / DICOM / kiosk, chuyên khoa.
- `EndToEndTests`: cả luồng khám – chỉ định – kê đơn – viện phí – cấp phát, nội trú và XML BHYT qua giao diện web, với đúng cấu hình an toàn mặc định.
- `ScreenTests`: đăng nhập từng vai trò trên dữ liệu mẫu, đi theo mọi liên kết và thử các bộ lọc.
- `SaveTests`: mở các form sửa rồi lưu nguyên, dữ liệu không được đổi.
- `GridTests`: sắp xếp và lọc từng cột của các danh sách phân trang tại máy chủ, lọc không dấu, xuất Excel và quyền xuất.
- `BrowserTests`: mở ứng dụng bằng Chrome hoặc Edge có sẵn trên máy (Playwright, không tải trình duyệt riêng): sắp xếp, lọc, ẩn cột, Yêu thích, nút Excel và lỗi JavaScript ở mọi trang trên menu. Máy không có cả hai thì các bài này báo lỗi.

Chưa có kiểm thử tự động cho bố cục bản in; kéo đổi vị trí, độ rộng cột và cấu hình giao diện cũng chưa được kiểm trên trình duyệt.

- `PatientApiTests`: API của ứng dụng di động. Kiểm thử của chính ứng dụng nằm ở `mobile/test` (`flutter test`).

## Cấu trúc

```
HIS/
├─ src/HIS.Web/
│  ├─ Models/Entities/Entities.cs     – thực thể, enum, vai trò
│  ├─ Data/HisDbContext.cs, DbSeeder.cs
│  ├─ Services/                       – nghiệp vụ (Reception, Clinical, Paraclinical, Pharmacy, Inpatient, Billing, BhytXml, BillingCalculator, Record, Operation, ClinicalDecision, Portal, AiSummary, Alert, Analyzers, Dicom, Reminders, Wave4)
│  ├─ Controllers/, Views/, ViewModels/
│  └─ Infrastructure/Helpers.cs       – định dạng, filter lỗi nghiệp vụ, transaction, số chứng từ, đọc số bằng chữ
├─ Dockerfile, docker-compose.yml
├─ deploy-his.ps1, run-his.cmd, restore-his.ps1, test-his.ps1
├─ ops/                               – backup.sh, Caddyfile, db-app-role.sql
├─ .github/workflows/ci.yml
└─ tests/                             – HIS.Tests (xUnit)
```
