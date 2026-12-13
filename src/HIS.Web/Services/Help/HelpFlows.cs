namespace HIS.Web.Services.Help;

/// <summary>Kịch bản nghiệp vụ theo luồng. Sửa quy tắc nghiệp vụ thì sửa cả ở đây.</summary>
public static partial class HelpContent
{
    private static readonly Text Reception = ("Tiếp đón", "Reception");
    private static readonly Text Doctor = ("Bác sĩ", "Doctor");
    private static readonly Text Nurse = ("Điều dưỡng", "Nurse");
    private static readonly Text Para = ("Kỹ thuật viên CLS", "Lab / imaging technician");
    private static readonly Text Pharmacist = ("Dược sĩ", "Pharmacist");
    private static readonly Text Cashier = ("Thu ngân", "Cashier");
    private static readonly Text Assessor = ("Giám định BHYT", "Insurance assessor");
    private static readonly Text Manager = ("Ban giám đốc / quản trị", "Management / administrator");
    private static readonly Text Patient = ("Người bệnh", "Patient");

    private static PageLink ReceptionCreate => new(("Tiếp đón người bệnh", "Patient registration"), "/Reception/Create");
    private static PageLink ReceptionList => new(("Danh sách tiếp đón", "Registration list"), "/Reception");
    private static PageLink Patients => new(("Hồ sơ bệnh nhân", "Patient records"), "/Patients");
    private static PageLink Appointment => new(("Lịch hẹn khám", "Appointments"), "/Appointment");
    private static PageLink QueueDisplay => new(("Màn hình gọi số", "Queue display"), "/Queue/Display");
    private static PageLink Exam => new(("Phòng khám", "Consultation rooms"), "/Exam");
    private static PageLink Lab => new(("Xét nghiệm", "Laboratory"), "/Paraclinical?kind=lab");
    private static PageLink Imaging => new(("CĐHA – Thăm dò chức năng", "Imaging – functional tests"), "/Paraclinical?kind=imaging");
    private static PageLink Procedure => new(("Thủ thuật", "Procedures"), "/Paraclinical?kind=procedure");
    private static PageLink Inpatient => new(("Điều trị nội trú", "Inpatients"), "/Inpatient");
    private static PageLink Surgery => new(("Phẫu thuật – thủ thuật", "Surgery – procedures"), "/Surgery");
    private static PageLink Pharmacy => new(("Cấp phát thuốc", "Drug dispensing"), "/Pharmacy");
    private static PageLink Stock => new(("Tồn kho", "Stock"), "/Pharmacy/Stock");
    private static PageLink Expiry => new(("Thuốc cận hạn", "Expiring drugs"), "/Pharmacy/Expiry");
    private static PageLink GoodsReceipt => new(("Nhập kho", "Goods receipt"), "/Pharmacy/Receipt");
    private static PageLink StockTransfer => new(("Chuyển kho", "Stock transfer"), "/Pharmacy/Transfer");
    private static PageLink Transactions => new(("Phiếu kho", "Stock slips"), "/Pharmacy/Transactions");
    private static PageLink Tender => new(("Hợp đồng thầu", "Tender contracts"), "/Tender");
    private static PageLink Billing => new(("Thu ngân", "Cashier"), "/Billing");
    private static PageLink Cashbook => new(("Sổ thu tiền", "Cashbook"), "/Billing/Cashbook");
    private static PageLink Insurance => new(("Giám định BHYT (XML)", "Insurance review (XML)"), "/Insurance");
    private static PageLink Dashboard => new(("Phân tích điều hành", "Management analytics"), "/Dashboard");
    private static PageLink Revenue => new(("Doanh thu viện phí", "Fee revenue"), "/Reports/Revenue");
    private static PageLink Activity => new(("Hoạt động KCB", "Clinical activity"), "/Reports/Activity");
    private static PageLink Audit => new(("Nhật ký truy cập", "Access log"), "/Reports/Audit");
    private static PageLink Users => new(("Người dùng", "Users"), "/Users");
    private static PageLink Departments => new(("Khoa / phòng", "Departments"), "/Catalog/Departments");
    private static PageLink Services => new(("Dịch vụ kỹ thuật", "Clinical services"), "/Catalog/Services");
    private static PageLink Drugs => new(("Danh mục thuốc", "Drug catalog"), "/Catalog/Drugs");
    private static PageLink Interactions => new(("Tương tác thuốc", "Drug interactions"), "/Catalog/Interactions");
    private static PageLink Beds => new(("Giường bệnh", "Beds"), "/Catalog/Beds");
    private static PageLink PortalLogin => new(("Cổng người bệnh", "Patient portal"), "/Portal/Login");

    public static readonly Flow[] Flows =
    {
        new("ngoai-tru-bhyt", ("Khám ngoại trú có BHYT", "Outpatient visit with health insurance"),
            ("Người bệnh có thẻ BHYT đến khám, làm cận lâm sàng, được kê đơn và về trong ngày.", "An insured patient is examined, has tests, receives a prescription and goes home the same day."),
            ("Hồ sơ ở trạng thái Đã thanh toán, thuốc đã cấp, bệnh án đã ký; hồ sơ sẵn sàng đưa vào lô XML giám định.", "The encounter is Paid, drugs are dispensed, the record is signed and ready for an insurance XML batch."),
            new Step[]
            {
                new(Reception, ("Tiếp đón, kiểm tra thẻ", "Register and check the card"),
                    ("Tìm bệnh nhân cũ theo tên, CCCD, điện thoại hoặc số thẻ; nếu mới thì nhập thông tin. Nhập số thẻ 15 ký tự, hạn thẻ, nơi đăng ký ban đầu, đúng / không đúng tuyến. Chọn phòng khám, dịch vụ khám và in số thứ tự.",
                     "Search for an existing patient by name, national ID, phone or card number, or enter a new one. Enter the 15-character card number, validity, registered facility and in / out of network. Choose the room and consultation service, then print the queue number."), ReceptionCreate, ReceptionList),
                new(Doctor, ("Gọi số và khám", "Call the number and examine"),
                    ("Mở phòng khám, bấm Gọi để hiện số trên màn hình chờ, mở bệnh án. Ghi sinh hiệu, lý do, bệnh sử, khám và chẩn đoán chính ICD-10.",
                     "Open the consultation room, press Call to show the number on the waiting screen, then open the record. Enter vital signs, reason, history, examination and the primary ICD-10 diagnosis."), Exam, QueueDisplay),
                new(Doctor, ("Chỉ định cận lâm sàng", "Order tests"),
                    ("Trong bệnh án, thẻ Cận lâm sàng: chọn dịch vụ và tạo phiếu chỉ định. Người bệnh BHYT không phải đóng tiền trước.",
                     "On the record's Paraclinical tab, select services and create an order slip. Insured patients do not pay in advance."), Exam),
                new(Para, ("Thực hiện và duyệt kết quả", "Perform and approve results"),
                    ("Mở danh sách chờ, nhập kết quả theo từng chỉ số (tự gắn cờ cao / thấp) rồi Duyệt & trả kết quả. Kết quả đã duyệt không sửa được.",
                     "Open the worklist, enter each parameter (high / low flags are added automatically), then Approve & release. Approved results cannot be changed."), Lab, Imaging),
                new(Doctor, ("Kê đơn và kết thúc khám", "Prescribe and finish"),
                    ("Kê đơn ở thẻ Đơn thuốc; hệ thống cảnh báo dị ứng, trùng hoạt chất, tương tác và chức năng thận – muốn kê tiếp phải tích xác nhận. Kết thúc khám: chọn kết quả, hình thức ra viện, lời dặn. Còn chỉ định chưa có kết quả thì chưa kết thúc được.",
                     "Prescribe on the Prescription tab; the system warns about allergies, duplicate ingredients, interactions and kidney function – you must confirm to proceed. Finish the consultation with outcome, discharge type and advice. It cannot be finished while orders have no result."), Exam),
                new(Cashier, ("Thanh toán", "Settle the fees"),
                    ("Mở hồ sơ chờ thanh toán: BHYT trả theo mức hưởng của thẻ, người bệnh trả phần cùng chi trả. Quyết toán, in bảng kê 01/BV và phiếu thu. Hồ sơ bị khóa sau khi quyết toán.",
                     "Open the encounter awaiting payment: insurance pays by the card's benefit level, the patient pays the co-payment. Settle, then print statement 01/BV and the receipt. The encounter is locked afterwards."), Billing),
                new(Pharmacist, ("Cấp phát thuốc", "Dispense"),
                    ("Đơn ngoại trú chỉ cấp được sau khi đã thanh toán. Kho xuất theo lô hết hạn trước (FEFO), in đơn kèm thuốc.",
                     "Outpatient prescriptions can be dispensed only after payment. Stock is issued first-expiry-first-out; print the prescription with the drugs."), Pharmacy),
                new(Doctor, ("Ký xác nhận bệnh án", "Sign the record"),
                    ("Mở bệnh án, nhập lại mật khẩu để ký. Nội dung chuyên môn bị khóa; muốn sửa phải hủy chữ ký và ghi lý do.",
                     "Open the record and re-enter your password to sign. Clinical content is locked; to change it, revoke the signature with a reason."), Exam),
            }),

        new("ngoai-tru-thu-phi", ("Khám ngoại trú thu phí", "Self-pay outpatient visit"),
            ("Người bệnh không dùng BHYT: đóng tiền dịch vụ trước khi thực hiện cận lâm sàng.", "A patient without insurance pays for services before tests are performed."),
            ("Tiền đã thu trước được trừ khi quyết toán; không thu trùng.", "Prepaid amounts are deducted at settlement; nothing is collected twice."),
            new Step[]
            {
                new(Reception, ("Tiếp đón đối tượng thu phí", "Register as self-pay"), ("Chọn đối tượng Thu phí; không cần thông tin thẻ.", "Choose Self-pay; no card details are needed."), ReceptionCreate),
                new(Doctor, ("Khám và chỉ định", "Examine and order"), ("Sau khi tạo phiếu chỉ định, hệ thống nhắc người bệnh ra quầy thu ngân.", "After the order slip is created the system reminds you to send the patient to the cashier."), Exam),
                new(Cashier, ("Thu trước dịch vụ", "Prepay services"), ("Mở hồ sơ, chọn các dịch vụ cần thu ở mục Thu trước dịch vụ cận lâm sàng.", "Open the encounter and tick the services under Prepay paraclinical services."), Billing),
                new(Para, ("Thực hiện dịch vụ", "Perform the service"), ("Dịch vụ chưa đóng tiền không bắt đầu được (cấp cứu và nội trú được miễn quy tắc này).", "Unpaid services cannot be started (emergencies and inpatients are exempt)."), Lab, Imaging),
                new(Doctor, ("Kê đơn, kết thúc khám", "Prescribe and finish"), ("Như luồng BHYT.", "Same as the insured flow."), Exam),
                new(Cashier, ("Quyết toán", "Settle"), ("Thu phần còn lại (gồm tiền thuốc); nếu đã thu thừa thì hoàn trả.", "Collect the balance including drugs; refund any excess."), Billing, Cashbook),
                new(Pharmacist, ("Cấp phát thuốc", "Dispense"), ("Cấp đơn đã thanh toán.", "Dispense the paid prescription."), Pharmacy),
            }),

        new("cap-cuu-noi-tru", ("Cấp cứu, nhập viện và điều trị nội trú", "Emergency, admission and inpatient care"),
            ("Từ tiếp đón cấp cứu đến khi ra viện: giường, phiếu điều trị, y lệnh, tạm ứng và quyết toán.", "From emergency registration to discharge: beds, treatment notes, orders, deposits and settlement."),
            ("Ngày giường được tính tự động; mã lượt KCB giữ nguyên, loại hình chuyển sang nội trú.", "Bed days are calculated automatically; the encounter code is kept and the type becomes inpatient."),
            new Step[]
            {
                new(Reception, ("Tiếp đón cấp cứu", "Emergency registration"), ("Đánh dấu Cấp cứu: được coi là đúng tuyến và không phải đóng tiền trước.", "Tick Emergency: treated as in-network, no prepayment required."), ReceptionCreate),
                new(Doctor, ("Khám và chỉ định nhập viện", "Examine and admit"), ("Nhập chẩn đoán vào viện rồi Chỉ định nhập viện, chọn khoa điều trị.", "Enter the admission diagnosis, then Order admission and choose the department."), Exam),
                new(Nurse, ("Xếp giường", "Assign a bed"), ("Xem sơ đồ giường, mở bệnh án và xếp giường thuộc khoa đang điều trị.", "Check the bed map, open the record and assign a bed in the treating department."), Inpatient),
                new(Cashier, ("Thu tạm ứng", "Take a deposit"), ("Số tiền là bội số của 1.000 đ.", "Amounts are multiples of 1,000 VND."), Billing),
                new(Doctor, ("Điều trị hằng ngày", "Daily treatment"), ("Ghi phiếu điều trị (diễn biến, y lệnh, chăm sóc), chỉ định cận lâm sàng, ra y lệnh thuốc từ kho nội trú.", "Record treatment notes (progress, orders, nursing care), order tests and issue medication orders from the inpatient store."), Inpatient),
                new(Pharmacist, ("Cấp y lệnh", "Dispense the orders"), ("Cấp ngay, không chờ thanh toán.", "Dispensed immediately, without waiting for payment."), Pharmacy),
                new(Doctor, ("Chuyển khoa (nếu cần)", "Transfer (if needed)"), ("Khoa mới phải xếp giường lại.", "The new department assigns a bed again."), Inpatient),
                new(Doctor, ("Cho ra viện", "Discharge"), ("Cần chẩn đoán ra viện, phương pháp điều trị; không còn chỉ định chưa có kết quả hoặc y lệnh chưa cấp; người bệnh đã được xếp giường.", "Requires discharge diagnosis and treatment method, no pending results or undispensed orders, and a bed must have been assigned."), Inpatient),
                new(Cashier, ("Quyết toán ra viện", "Discharge settlement"), ("Trừ tạm ứng, thu thêm hoặc hoàn phần thừa.", "Deduct the deposit, collect the balance or refund the excess."), Billing),
            }),

        new("phau-thuat", ("Phẫu thuật – thủ thuật và vật tư", "Surgery, procedures and supplies"),
            ("Lên lịch từ chỉ định, thực hiện ca, tường trình và tính vật tư đã dùng.", "Schedule from an order, perform the case, write the report and charge supplies used."),
            ("Chỉ định có kết quả, vật tư đã trừ kho và tính vào chi phí của người bệnh.", "The order has a result; supplies are deducted from stock and charged to the patient."),
            new Step[]
            {
                new(Doctor, ("Chỉ định thủ thuật", "Order the procedure"), ("Chỉ định dịch vụ nhóm Thủ thuật, phẫu thuật.", "Order a service of the Procedures, surgery group."), Exam, Inpatient),
                new(Doctor, ("Lên lịch ca", "Schedule the case"), ("Chọn phòng mổ, giờ, thời lượng, phẫu thuật viên chính và ekip. Hệ thống chặn trùng phòng, trùng người.", "Choose the room, time, duration, lead surgeon and team. Room and staff clashes are blocked."), Surgery),
                new(Nurse, ("Xuất vật tư", "Issue supplies"), ("Từ bệnh án, mở Vật tư tiêu hao, chọn kho và số lượng; hoàn trả cả phiếu nếu không dùng.", "From the record open Consumable supplies, choose the store and quantities; return the whole slip if unused."), Surgery),
                new(Doctor, ("Bắt đầu và hoàn thành", "Start and complete"), ("Bắt đầu ca, sau đó nhập chẩn đoán sau mổ, phương pháp vô cảm, tường trình và hoàn thành.", "Start the case, then enter post-operative diagnosis, anaesthesia, operative report and complete it."), Surgery, Procedure),
            }),

        new("duoc", ("Dược: thầu, nhập, chuyển, cấp phát, kiểm kê", "Pharmacy: tender, receipt, transfer, dispensing, stock count"),
            ("Vòng đời của thuốc và vật tư từ hợp đồng thầu đến khi xuất cho người bệnh.", "The life of drugs and supplies from tender contract to the patient."),
            ("Tồn kho theo lô – hạn dùng luôn khớp với phiếu nhập xuất.", "Stock by lot and expiry always matches the stock slips."),
            new Step[]
            {
                new(Pharmacist, ("Khai hợp đồng thầu", "Record tender contracts"), ("Hàng nhập từ nhà cung cấp có hợp đồng không được vượt đơn giá và số lượng trúng thầu.", "Receipts from a contracted supplier cannot exceed the awarded price and quantity."), Tender),
                new(Pharmacist, ("Nhập kho chính", "Receive into the main store"), ("Chọn nhà cung cấp, số hóa đơn, từng dòng có số lô và hạn dùng.", "Choose the supplier and invoice number; every line needs a lot number and expiry date."), GoodsReceipt),
                new(Pharmacist, ("Chuyển cho kho cấp phát", "Supply the dispensing stores"), ("Chuyển từ kho chính sang kho ngoại trú, nội trú; lô hết hạn trước đi trước.", "Move stock to the outpatient and inpatient stores, first expiry first."), StockTransfer),
                new(Pharmacist, ("Cấp phát", "Dispense"), ("Cấp đơn ngoại trú đã thanh toán và y lệnh nội trú.", "Dispense paid outpatient prescriptions and inpatient orders."), Pharmacy),
                new(Pharmacist, ("Theo dõi hạn dùng, kiểm kê", "Monitor expiry, count stock"), ("Xuất hủy lô hết hạn; điều chỉnh khi số thực tế lệch sổ sách (phải ghi lý do).", "Write off expired lots; adjust when the count differs from the books (a reason is required)."), Expiry, Stock, Transactions),
            }),

        new("giam-dinh", ("Giám định BHYT: lập lô XML", "Insurance review: XML batches"),
            ("Đưa hồ sơ BHYT đã quyết toán trong tháng vào lô dữ liệu gửi cổng giám định.", "Put the month's settled insured encounters into a batch for the review portal."),
            ("Có tệp GIAMDINHHS (XML1–XML5) để tải về. Cần đối chiếu đặc tả hiện hành trước khi gửi thật.", "A GIAMDINHHS file (XML1–XML5) to download. Check the current specification before real submission."),
            new Step[]
            {
                new(Assessor, ("Lập lô theo tháng", "Create the monthly batch"), ("Chọn tháng quyết toán. Hồ sơ thiếu thông tin hành chính sẽ được liệt kê để sửa trước.", "Choose the settlement month. Records with missing administrative data are listed to be fixed first."), Insurance),
                new(Assessor, ("Xem trước và tải", "Preview and download"), ("Mở lô, xem nội dung đã giải mã, tải XML.", "Open the batch, view the decoded content and download the XML."), Insurance),
                new(Assessor, ("Sửa hồ sơ đã nằm trong lô", "Correct a record already in a batch"), ("Gỡ lô, sau đó thu ngân mở khóa hồ sơ (ghi lý do), sửa rồi quyết toán lại và lập lô mới.", "Remove the batch, then the cashier unlocks the encounter (with a reason), correct it, settle again and create a new batch."), Insurance, Billing),
            }),

        new("lich-hen-goi-so", ("Đặt lịch hẹn và gọi số", "Appointments and queue"),
            ("Hẹn khám trước, tiếp đón từ lịch hẹn và gọi số tại phòng khám.", "Book in advance, register from the appointment and call numbers at the room."),
            ("Người bệnh thấy số được gọi trên màn hình chờ; tên không hiển thị.", "Patients see the called number on the waiting screen; names are not shown."),
            new Step[]
            {
                new(Reception, ("Đặt lịch", "Book"), ("Chọn phòng khám và giờ; mỗi khung giờ có giới hạn số lượt. Người bệnh cũng tự đặt được trên cổng.", "Choose room and time; each slot has a limit. Patients can also book through the portal."), Appointment),
                new(Reception, ("Tiếp đón khi đến", "Register on arrival"), ("Bấm tiếp đón từ lịch hẹn để điền sẵn thông tin.", "Register from the appointment so details are pre-filled."), Appointment, ReceptionCreate),
                new(Reception, ("Mở màn hình chờ", "Open the waiting screen"), ("Mở trên máy đặt ở khu chờ, bấm Bật đọc số nếu cần.", "Open it on the waiting-area screen and turn announcements on if wanted."), QueueDisplay),
                new(Doctor, ("Gọi người bệnh", "Call the patient"), ("Bấm Gọi ở trang Phòng khám.", "Press Call on the consultation room page."), Exam),
            }),

        new("cong-nguoi-benh", ("Cổng người bệnh", "Patient portal"),
            ("Cấp tài khoản để người bệnh xem kết quả, đơn thuốc và đặt lịch. Cổng mặc định tắt.", "Give patients an account to see results and prescriptions and book visits. The portal is off by default."),
            ("Người bệnh chỉ thấy lượt khám đã kết thúc và kết quả đã duyệt.", "Patients see only finished visits and approved results."),
            new Step[]
            {
                new(Reception, ("Cấp mã kích hoạt", "Issue an activation code"), ("Xác minh đúng người, mở trang bệnh nhân và cấp mã (hiện một lần, hạn 7 ngày).", "Verify identity, open the patient page and issue a code (shown once, valid 7 days)."), Patients),
                new(Patient, ("Kích hoạt", "Activate"), ("Nhập mã bệnh nhân, ngày sinh, mã kích hoạt và đặt mật khẩu.", "Enter patient code, date of birth and activation code, then set a password."), PortalLogin),
                new(Patient, ("Xem và đặt lịch", "View and book"), ("Xem lịch sử khám, kết quả, đơn thuốc, chi phí; đặt hoặc hủy lịch hẹn.", "View visits, results, prescriptions and costs; book or cancel appointments."), PortalLogin),
                new(Reception, ("Khóa khi cần", "Lock when needed"), ("Khóa / mở tài khoản ở trang bệnh nhân.", "Lock or unlock the account on the patient page."), Patients),
            }),

        new("ho-so-benh-an", ("Bệnh án: ký, khóa, sửa và quyền riêng tư", "Medical records: signing, locking, editing and privacy"),
            ("Quy tắc bảo vệ tính toàn vẹn và quyền truy cập bệnh án.", "Rules protecting record integrity and access."),
            ("Mọi lần xem, sửa, ký đều để lại dấu vết.", "Every view, edit and signature leaves a trace."),
            new Step[]
            {
                new(Doctor, ("Ký xác nhận", "Sign"), ("Hồ sơ đã kết thúc khám / ra viện, có chẩn đoán chính, không còn chỉ định chờ kết quả. Đây không phải chữ ký số có chứng thư CA.", "The record must be finished, have a primary diagnosis and no pending results. This is not a CA-certified digital signature."), Exam, Inpatient),
                new(Doctor, ("Sửa sau khi ký", "Edit after signing"), ("Hủy chữ ký (ghi lý do; chỉ người ký hoặc ban giám đốc / quản trị), sửa, ký lại. Lịch sử sửa đổi lưu giá trị cũ → mới.", "Revoke with a reason (signer or management only), edit, sign again. The change history keeps old → new values."), Exam),
                new(Reception, ("Đồng ý xử lý dữ liệu", "Data consent"), ("Ghi nhận đồng ý hoặc rút đồng ý ở trang bệnh nhân.", "Record consent or withdrawal on the patient page."), Patients),
                new(Doctor, ("Truy cập khẩn cấp", "Emergency access"), ("Bác sĩ, điều dưỡng chỉ mở bệnh án trong phạm vi khoa mình. Ngoài phạm vi phải ghi lý do, hiệu lực 12 giờ.", "Doctors and nurses open only records within their department. Outside it they must state a reason; access lasts 12 hours."), Exam),
                new(Manager, ("Rà soát nhật ký", "Review the logs"), ("Kiểm tra định kỳ truy cập khẩn cấp và thao tác bất thường.", "Regularly review emergency access and unusual actions."), Audit),
            }),

        new("quan-tri", ("Quản trị, danh mục và báo cáo", "Administration, catalogs and reports"),
            ("Chuẩn bị hệ thống trước khi vận hành và theo dõi hoạt động hằng ngày.", "Set the system up before use and monitor daily operations."),
            ("Người dùng đúng vai trò, danh mục đầy đủ, số liệu điều hành cập nhật.", "Users have the right roles, catalogs are complete and management figures are up to date."),
            new Step[]
            {
                new(Manager, ("Khai danh mục", "Set up catalogs"), ("Khoa phòng, giường, dịch vụ và chỉ số xét nghiệm, thuốc, tương tác thuốc.", "Departments, beds, services and lab parameters, drugs and interactions."), Departments, Beds, Services, Drugs, Interactions),
                new(Manager, ("Tạo người dùng", "Create users"), ("Gán vai trò và khoa; đổi hoặc khóa mọi tài khoản mẫu trước khi dùng thật.", "Assign roles and departments; change or lock all demo accounts before real use."), Users),
                new(Manager, ("Theo dõi", "Monitor"), ("Lượt khám, thực thu, công suất giường, thời gian chờ, bệnh thường gặp.", "Visits, collections, bed occupancy, waiting times, common diseases."), Dashboard, Revenue, Activity),
            }),
    };
}
