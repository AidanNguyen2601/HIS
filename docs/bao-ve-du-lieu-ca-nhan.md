# Hồ sơ bảo vệ dữ liệu cá nhân – BẢN NHÁP

Đây là khung để đơn vị hoàn thiện, **không phải hồ sơ đã được thẩm định pháp lý**. Người phụ trách pháp chế cần đối chiếu với Luật Bảo vệ dữ liệu cá nhân và văn bản hướng dẫn đang hiệu lực, rồi điền các chỗ `[...]`.

## 1. Đơn vị xử lý dữ liệu

- Tên, mã cơ sở khám chữa bệnh: [...]
- Người đại diện: [...]
- Người / bộ phận phụ trách bảo vệ dữ liệu cá nhân: [...]

## 2. Dữ liệu hệ thống lưu

| Nhóm | Nội dung | Loại |
|---|---|---|
| Người bệnh | Họ tên, ngày sinh, giới tính, dân tộc, quốc tịch, địa chỉ, điện thoại, CCCD, thẻ BHYT, người thân | Cơ bản |
| Sức khỏe | Sinh hiệu, chẩn đoán, chỉ định, kết quả, đơn thuốc, phẫu thuật, biểu mẫu bệnh án, dị ứng, nhóm máu, truyền máu, tiêm chủng | Nhạy cảm |
| Ảnh y khoa | Ảnh chụp trong máy chủ PACS (khi bật), lưu ngoài CSDL HIS | Nhạy cảm |
| Đặt lịch, lấy số | Họ tên, điện thoại, lý do khám nhập ở trang đặt lịch (khi bật) | Cơ bản; lý do khám là dữ liệu sức khỏe |
| Tài chính | Chi phí, phiếu thu chi, số hóa đơn | Cơ bản |
| Nhân viên | Tài khoản, vai trò, khoa, số chứng chỉ hành nghề, khóa xác thực 2 lớp | Cơ bản |
| Nhật ký | Truy cập bệnh án, thay đổi dữ liệu, địa chỉ IP | Cơ bản |

## 3. Mục đích và căn cứ

- Khám chữa bệnh, lập bệnh án, thanh toán, giám định BHYT, báo cáo theo quy định.
- Căn cứ pháp lý: [...]
- Ghi nhận đồng ý / rút đồng ý: thực hiện ở trang bệnh nhân.

## 4. Nơi nhận dữ liệu

| Nơi nhận | Khi nào | Ghi chú |
|---|---|---|
| Cơ quan BHXH | Đơn vị tự tải tệp XML và gửi | [...] |
| Phần mềm trung gian máy xét nghiệm / PACS | Khi bật khóa API | [...] |
| Máy phân tích, máy chụp trong mạng nội bộ | Khi bật nhận HL7 / ASTM hoặc PACS; worklist gửi họ tên, ngày sinh, giới tính, mã bệnh nhân. Truyền không mã hóa | Mặc định tắt |
| Nhà cung cấp SMS / Zalo | Khi bật nhắc lịch: số điện thoại, mã lịch hẹn, giờ hẹn; không gửi thông tin bệnh | Mặc định tắt; cần hợp đồng xử lý dữ liệu |
| Máy chủ thư, cổng SMS cảnh báo | Khi cấu hình cảnh báo: không có dữ liệu người bệnh, có thể có tên đăng nhập nhân viên | Mặc định tắt |
| Hệ thống đọc FHIR | Khi bật khóa FHIR | [...] |
| Dịch vụ AI bên ngoài (Anthropic) | Khi bật trợ lý AI; có chuyển dữ liệu ra nước ngoài | Mặc định tắt; cần đánh giá riêng trước khi bật |

## 5. Biện pháp kỹ thuật đang có

- Đăng nhập có khóa tạm khi sai nhiều lần; xác thực 2 lớp (tự bật hoặc bắt buộc theo vai trò khi cấu hình), khóa bí mật được mã hóa; phiên tự hết hạn.
- Cảnh báo khi tài khoản bị khóa hoặc dùng quyền truy cập khẩn cấp (email / SMS khi cấu hình).
- Phân quyền theo vai trò và khoa; truy cập khẩn cấp phải ghi lý do.
- Nhật ký truy cập và lịch sử sửa đổi; bệnh án đã ký bị khóa.
- CCCD, điện thoại che trong danh sách.
- HTTPS (khi bật cấu hình); sao lưu mã hóa và chép sang nơi thứ hai (khi cấu hình).

## 6. Việc đơn vị còn phải làm

- [ ] Phân công người phụ trách và quy định ai được cấp quyền gì.
- [ ] Bật HTTPS, mã hóa sao lưu, bắt buộc xác thực 2 lớp (`HIS_2FA_ROLES`) ít nhất cho quản trị và ban giám đốc.
- [ ] Sao lưu riêng và bảo vệ volume khóa (`his_keys`), ảnh PACS (`his_pacs`).
- [ ] Nếu bật đặt lịch trực tuyến / kiosk: thông báo xử lý dữ liệu cho người nhập số điện thoại và thu thập đồng ý theo quy định.
- [ ] Mã hóa ổ đĩa máy chủ; kiểm soát ra vào phòng máy.
- [ ] Quy trình tiếp nhận yêu cầu của chủ thể dữ liệu (xem, sửa, rút đồng ý).
- [ ] Quy trình phát hiện, xử lý và thông báo sự cố lộ lọt dữ liệu.
- [ ] Thời hạn lưu trữ và cách hủy dữ liệu, bản sao lưu.
- [ ] Đánh giá tác động xử lý dữ liệu cá nhân và nộp theo quy định.
- [ ] Đào tạo và cam kết bảo mật của nhân viên.
