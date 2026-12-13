namespace HIS.Web.Services.Help;

/// <summary>Sổ tay sử dụng. Ảnh chụp từ dữ liệu giả, xem wwwroot/help/</summary>
public static partial class HelpContent
{
    public static readonly Chapter[] Chapters =
    {
        new("bat-dau", ("Bắt đầu sử dụng", "Getting started"),
            ("Đăng nhập, làm quen màn hình, đổi ngôn ngữ và giao diện.", "Sign in, learn the screen, change language and appearance."),
            new Section[]
            {
                new(("Đăng nhập", "Sign in"), new Text[]
                {
                    ("Nhập tên đăng nhập và mật khẩu. Sai 5 lần liên tiếp thì tài khoản bị khóa tạm 15 phút.", "Enter your username and password. Five wrong attempts lock the account for 15 minutes."),
                    ("Mật khẩu do quản trị đặt phải đổi ngay ở lần đăng nhập đầu.", "A password set by the administrator must be changed at first sign-in."),
                    ("Không thao tác 30 phút thì phiên hết hạn. Rời máy hãy đăng xuất hoặc khóa máy.", "The session expires after 30 minutes of inactivity. Sign out or lock your computer when you leave."),
                }, "login"),
                new(("Màn hình chính", "Home screen"), new Text[]
                {
                    ("Menu bên trái chỉ hiện những phân hệ mà vai trò của bạn được dùng.", "The left menu shows only the modules your role may use."),
                    ("Thanh trên cùng có cờ ngôn ngữ, nút cấu hình giao diện và menu tài khoản.", "The top bar has the language flags, appearance settings and your account menu."),
                    ("Ctrl + B ẩn hoặc hiện menu.", "Ctrl + B hides or shows the menu."),
                }, "home", new(("Tổng quan", "Overview"), "/Home")),
                new(("Cấu hình giao diện", "Appearance"), new Text[]
                {
                    ("Đặt menu trái / phải / trên / dưới, thu gọn, chọn màu và cỡ chữ.", "Put the menu left / right / top / bottom, collapse it, choose colours and font size."),
                    ("Cấu hình lưu trên trình duyệt, riêng cho từng tài khoản.", "Settings are saved in the browser, per account."),
                }, "ui-settings"),
            }),

        new("tiep-don", ("Tiếp đón và hồ sơ bệnh nhân", "Reception and patient records"),
            ("Đăng ký lượt khám, cấp số và quản lý thông tin hành chính.", "Register visits, issue queue numbers and manage patient details."),
            new Section[]
            {
                new(("Tiếp đón người bệnh", "Register a patient"), new Text[]
                {
                    ("Tìm bệnh nhân cũ trước để tránh tạo trùng hồ sơ.", "Search for an existing patient first to avoid duplicates."),
                    ("Với BHYT: nhập số thẻ, hạn thẻ, nơi đăng ký ban đầu; đánh dấu đúng tuyến hoặc cấp cứu.", "For insurance: enter card number, validity and registered facility; mark in-network or emergency."),
                    ("Chọn phòng khám, dịch vụ khám rồi bấm Tiếp đón & in số thứ tự.", "Choose the room and consultation service, then Register & print queue number."),
                }, "reception-create", ReceptionCreate),
                new(("Danh sách tiếp đón", "Registration list"), new Text[]
                {
                    ("Lọc theo ngày, trạng thái; in lại phiếu; hủy lượt đang chờ khám (cần lý do).", "Filter by date and status; reprint tickets; cancel a waiting registration (reason required)."),
                }, "reception-list", ReceptionList),
                new(("Hồ sơ bệnh nhân", "Patient page"), new Text[]
                {
                    ("Sửa thông tin hành chính, xem lịch sử khám, ghi nhận đồng ý xử lý dữ liệu, cấp tài khoản cổng.", "Edit details, see visit history, record data consent and issue a portal account."),
                    ("Số CCCD và điện thoại được che trong danh sách.", "National ID and phone numbers are masked in lists."),
                }, "patient-details", Patients),
            }),

        new("lich-hen", ("Lịch hẹn và màn hình gọi số", "Appointments and queue display"),
            ("Đặt hẹn theo khung giờ và gọi số tại khu chờ.", "Book by time slot and call numbers in the waiting area."),
            new Section[]
            {
                new(("Lịch hẹn khám", "Appointments"), new Text[]
                {
                    ("Đặt cho hồ sơ có sẵn hoặc người mới (họ tên, điện thoại).", "Book for an existing record or a new person (name, phone)."),
                    ("Mỗi người một lịch trong ngày; mỗi khung giờ có giới hạn.", "One appointment per person per day; each slot has a limit."),
                }, "appointment", Appointment),
                new(("Màn hình gọi số", "Queue display"), new Text[]
                {
                    ("Hiện số đang gọi và số tiếp theo của từng phòng, không hiện tên.", "Shows the current and next numbers per room, no names."),
                }, "queue-display", QueueDisplay),
            }),

        new("kham-benh", ("Khám bệnh và bệnh án", "Consultation and medical record"),
            ("Dành cho bác sĩ và điều dưỡng.", "For doctors and nurses."),
            new Section[]
            {
                new(("Phòng khám", "Consultation room"), new Text[]
                {
                    ("Danh sách người bệnh đang chờ và đang khám; bấm Gọi để gọi số, Khám để mở bệnh án.", "Waiting and current patients; Call announces the number, Examine opens the record."),
                }, "exam", Exam),
                new(("Khám và chẩn đoán", "Examination and diagnosis"), new Text[]
                {
                    ("Đầu trang là thông tin người bệnh, dị ứng, cảnh báo NEWS2 / eGFR.", "The header shows patient details, allergies and NEWS2 / eGFR alerts."),
                    ("Ghi sinh hiệu, bệnh sử, khám lâm sàng, ICD-10 (gõ mã hoặc tên để gợi ý) rồi lưu.", "Record vital signs, history, examination and ICD-10 (type a code or name), then save."),
                }, "record-exam", Exam),
                new(("Chỉ định cận lâm sàng", "Ordering tests"), new Text[]
                {
                    ("Lọc dịch vụ, tích chọn, ghi chú cho khoa thực hiện và tạo phiếu.", "Filter services, tick them, add a note and create the order slip."),
                    ("Hủy chỉ định được khi chưa thực hiện và chưa thu tiền.", "An order can be cancelled if not yet performed or paid."),
                }, "record-orders"),
                new(("Kê đơn", "Prescribing"), new Text[]
                {
                    ("Chọn thuốc (hiện tồn khả dụng), số lượng, cách dùng, số ngày.", "Choose the drug (available stock is shown), quantity, instructions and days."),
                    ("Đọc kỹ cảnh báo an toàn; không có cảnh báo không có nghĩa là thuốc an toàn.", "Read safety warnings; no warning does not mean the drug is safe."),
                }, "record-rx"),
                new(("Ký xác nhận bệnh án", "Signing the record"), new Text[]
                {
                    ("Nhập lại mật khẩu để ký. Trang hiện người ký, giờ ký, mã kiểm tra và cảnh báo nếu nội dung bị thay đổi.", "Re-enter your password to sign. The page shows signer, time, check code and a warning if content changed."),
                }, "signature"),
            }),

        new("can-lam-sang", ("Cận lâm sàng", "Paraclinical"),
            ("Dành cho kỹ thuật viên xét nghiệm, chẩn đoán hình ảnh, thủ thuật.", "For laboratory, imaging and procedure staff."),
            new Section[]
            {
                new(("Danh sách chờ", "Worklist"), new Text[]
                {
                    ("Lọc theo trạng thái. Người bệnh thu phí ngoại trú phải đóng tiền trước khi bắt đầu.", "Filter by status. Self-pay outpatients must pay before the service starts."),
                }, "paraclinical", Lab),
                new(("Nhập và duyệt kết quả", "Entering and approving results"), new Text[]
                {
                    ("Xét nghiệm nhập theo chỉ số; hình ảnh, thăm dò nhập mô tả và kết luận.", "Lab tests are entered per parameter; imaging needs a description and conclusion."),
                    ("Lưu nháp để sửa tiếp; Duyệt & trả kết quả thì không sửa được nữa. In phiếu kết quả.", "Save a draft to continue later; approval is final. Print the result slip."),
                }, "paraclinical-result"),
            }),

        new("noi-tru", ("Điều trị nội trú", "Inpatient care"),
            ("Sơ đồ giường, phiếu điều trị, y lệnh và ra viện.", "Bed map, treatment notes, orders and discharge."),
            new Section[]
            {
                new(("Người bệnh nội trú và sơ đồ giường", "Inpatients and bed map"), new Text[]
                {
                    ("Lọc theo khoa; giường trống và giường đang dùng hiện khác màu.", "Filter by department; free and occupied beds are coloured differently."),
                }, "inpatient", Inpatient),
                new(("Bệnh án nội trú", "Inpatient record"), new Text[]
                {
                    ("Thẻ Điều trị nội trú: xếp / đổi giường, chuyển khoa, phiếu điều trị, ra viện.", "The Inpatient tab: assign / change bed, transfer, treatment notes, discharge."),
                    ("Ngày giường = ngày ra − ngày vào + 1, tính theo giường nằm cuối mỗi ngày.", "Bed days = discharge date − admission date + 1, charged to the bed occupied at the end of each day."),
                }, "record-treatment"),
            }),

        new("phau-thuat", ("Phẫu thuật và vật tư", "Surgery and supplies"),
            ("Lịch mổ, tường trình và vật tư tiêu hao.", "Theatre schedule, operative report and consumables."),
            new Section[]
            {
                new(("Lịch phẫu thuật – thủ thuật", "Surgery schedule"), new Text[]
                {
                    ("Cột trái là ca trong ngày, bên dưới là chỉ định chờ lên lịch.", "Today's cases and the orders still waiting to be scheduled."),
                }, "surgery", Surgery),
                new(("Vật tư tiêu hao", "Consumable supplies"), new Text[]
                {
                    ("Mở từ bệnh án. Chọn kho và số lượng; xuất kho đồng thời tính phí cho người bệnh.", "Opened from the record. Choose store and quantity; issuing also charges the patient."),
                }, "supply-use"),
            }),

        new("duoc", ("Dược", "Pharmacy"),
            ("Cấp phát, tồn kho, nhập, chuyển và hợp đồng thầu.", "Dispensing, stock, receipts, transfers and tenders."),
            new Section[]
            {
                new(("Cấp phát thuốc", "Dispensing"), new Text[] { ("Đơn chờ cấp; đơn ngoại trú chưa thanh toán không cấp được.", "Pending prescriptions; unpaid outpatient ones cannot be dispensed.") }, "pharmacy", Pharmacy),
                new(("Tồn kho", "Stock"), new Text[] { ("Tồn còn hạn, tồn khả dụng, hạn gần nhất; bấm vào thuốc để xem lô, kiểm kê, xuất hủy.", "Unexpired and available stock, nearest expiry; open a drug to see lots, adjust or write off.") }, "stock", Stock),
                new(("Nhập kho", "Goods receipt"), new Text[] { ("Nhập vào kho chính, mỗi dòng có số lô, hạn dùng, đơn giá.", "Receive into the main store with lot, expiry and price on every line.") }, "goods-receipt", GoodsReceipt),
                new(("Chuyển kho", "Stock transfer"), new Text[] { ("Cấp thuốc từ kho chính cho kho cấp phát, xuất theo FEFO.", "Supply dispensing stores from the main store, FEFO.") }, "stock-transfer", StockTransfer),
                new(("Thuốc cận hạn", "Expiring drugs"), new Text[] { ("Lô sắp hết hạn hoặc đã hết hạn còn tồn.", "Lots expiring soon or expired with stock left.") }, "expiry", Expiry),
                new(("Hợp đồng thầu", "Tender contracts"), new Text[] { ("Theo dõi số đã nhập và còn lại của từng mặt hàng trúng thầu.", "Track received and remaining quantity of each awarded item.") }, "tender", Tender),
            }),

        new("vien-phi", ("Viện phí", "Billing"),
            ("Thu trước, tạm ứng, quyết toán và sổ thu.", "Prepayment, deposits, settlement and cashbook."),
            new Section[]
            {
                new(("Danh sách thu ngân", "Cashier list"), new Text[] { ("Hồ sơ chờ thanh toán, nội trú cần tạm ứng, hồ sơ đã quyết toán.", "Encounters awaiting payment, inpatients for deposits, settled encounters.") }, "billing", Billing),
                new(("Bảng kê chi phí và thanh toán", "Statement and payment"), new Text[]
                {
                    ("Chi phí theo nhóm, phần BHYT, người bệnh cùng chi trả và tự trả.", "Costs by group with insurance, co-payment and self-pay parts."),
                    ("Chọn hình thức tiền mặt, thẻ hoặc chuyển khoản; mã VietQR không tự đối soát.", "Choose cash, card or transfer; the VietQR code does not reconcile automatically."),
                }, "billing-details"),
                new(("Sổ thu tiền", "Cashbook"), new Text[] { ("Phiếu thu, chi theo ngày và hình thức; in lại phiếu.", "Receipts and payments by date and method; reprint.") }, "cashbook", Cashbook),
            }),

        new("giam-dinh", ("Giám định BHYT", "Insurance review"),
            ("Lập và tải lô XML.", "Create and download XML batches."),
            new Section[]
            {
                new(("Lập lô", "Creating a batch"), new Text[] { ("Chọn tháng quyết toán rồi Tạo lô XML cho hồ sơ chưa gửi.", "Choose the settlement month and create a batch of unsubmitted records.") }, "insurance", Insurance),
                new(("Chi tiết lô", "Batch details"), new Text[] { ("Danh sách hồ sơ, xem trước XML, tải về hoặc gỡ lô.", "Records, XML preview, download or remove the batch.") }, "insurance-batch"),
            }),

        new("cong-nguoi-benh", ("Cổng người bệnh", "Patient portal"),
            ("Giao diện người bệnh nhìn thấy. Cần bật HIS_PORTAL_ENABLED.", "What patients see. Requires HIS_PORTAL_ENABLED."),
            new Section[]
            {
                new(("Đăng nhập", "Sign in"), new Text[] { ("Đăng nhập bằng mã bệnh nhân và mật khẩu, hoặc kích hoạt lần đầu bằng mã nhận tại quầy.", "Sign in with patient code and password, or activate with the code from reception.") }, "portal-login", PortalLogin),
                new(("Lịch sử khám", "Visit history"), new Text[] { ("Các lượt khám đã kết thúc.", "Finished visits.") }, "portal-home"),
                new(("Xem kết quả", "Results"), new Text[] { ("Kết quả đã duyệt, đơn thuốc và chi phí. Cổng không ẩn kết quả nhạy cảm.", "Approved results, prescriptions and costs. The portal does not hide sensitive results.") }, "portal-visit"),
            }),

        new("bao-cao", ("Phân tích và báo cáo", "Analytics and reports"),
            ("Số liệu điều hành, doanh thu, hoạt động và nhật ký.", "Management figures, revenue, activity and logs."),
            new Section[]
            {
                new(("Phân tích điều hành", "Management analytics"), new Text[] { ("Theo 7 / 30 / 90 ngày.", "Over 7 / 30 / 90 days.") }, "dashboard", Dashboard),
                new(("Doanh thu viện phí", "Fee revenue"), new Text[] { ("Chi phí theo ngày quyết toán; thực thu theo ngày lập phiếu.", "Costs by settlement date; collections by receipt date.") }, "revenue", Revenue),
                new(("Hoạt động KCB", "Clinical activity"), new Text[] { ("Lượt khám, ngày điều trị bình quân, bệnh thường gặp, dịch vụ nhiều nhất.", "Visits, average stay, common diseases, top services.") }, "activity", Activity),
                new(("Nhật ký truy cập", "Access log"), new Text[] { ("Ai xem, sửa bệnh án nào, khi nào, từ địa chỉ nào.", "Who viewed or changed which record, when and from where.") }, "audit", Audit),
            }),

        new("danh-muc", ("Danh mục và người dùng", "Catalogs and users"),
            ("Dành cho quản trị, ban giám đốc; dược sĩ quản lý danh mục thuốc.", "For administrators and management; pharmacists manage the drug catalog."),
            new Section[]
            {
                new(("Dịch vụ kỹ thuật", "Clinical services"), new Text[] { ("Mã, giá BHYT, giá thu phí, khoa thực hiện, chỉ số xét nghiệm.", "Code, insurance and self-pay price, performing department, lab parameters.") }, "services", Services),
                new(("Danh mục thuốc", "Drug catalog"), new Text[] { ("Hoạt chất (dùng kiểm tra dị ứng, tương tác), tỷ lệ BHYT, tồn tối thiểu, đánh dấu vật tư.", "Ingredients (used for allergy and interaction checks), coverage rate, minimum stock, supply flag.") }, "drugs", Drugs),
                new(("Người dùng", "Users"), new Text[] { ("Tạo tài khoản, gán vai trò và khoa, khóa tài khoản.", "Create accounts, assign role and department, lock accounts.") }, "users", Users),
            }),
    };
}
