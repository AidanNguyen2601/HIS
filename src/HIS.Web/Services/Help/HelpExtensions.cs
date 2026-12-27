namespace HIS.Web.Services.Help;

/// <summary>Kịch bản và sổ tay cho đợt 3–4, cảnh báo hệ thống, xác thực 2 lớp bắt buộc và biểu mẫu theo mẫu chính thức</summary>
public static partial class HelpContent
{
    private static PageLink Kiosk => new(("Kiosk lấy số", "Ticket kiosk"), "/Kiosk");
    private static PageLink Booking => new(("Đặt lịch trực tuyến", "Online booking"), "/Booking");
    private static PageLink Tickets => new(("Số chờ tiếp đón", "Reception queue"), "/Ticket");
    private static PageLink Alerts => new(("Cảnh báo hệ thống", "System alerts"), "/Alerts");
    private static PageLink Bieu14 => new(("Biểu 14 (ICD-10)", "Form 14 (ICD-10)"), "/Reports/Bieu14");
    private static PageLink Vaccination => new(("Tiêm chủng", "Vaccination"), "/Vaccination");
    private static PageLink BloodBank => new(("Kho máu", "Blood bank"), "/Blood");
    private static PageLink Antibiotic => new(("Duyệt kháng sinh", "Antibiotic approval"), "/Antibiotic");
    private static PageLink AntibioticUse => new(("Báo cáo sử dụng kháng sinh", "Antibiotic use report"), "/Antibiotic/Usage");
    private static PageLink Equipments => new(("Thiết bị, tài sản", "Equipment and assets"), "/Equipment");
    private static PageLink Specialties => new(("Chuyên khoa và bác sĩ", "Specialties and doctors"), "/Catalog/Specialties");
    private static PageLink Schedules => new(("Lịch khám bác sĩ", "Doctor schedules"), "/Catalog/Schedules");
    private static PageLink OnlinePayments => new(("Thanh toán trực tuyến", "Online payments"), "/OnlinePayment");

    private static Flow[] ExtensionFlows => new Flow[]
    {
        new("dat-lich-chuyen-khoa", ("Đặt lịch theo chuyên khoa và thanh toán trực tuyến", "Booking by specialty with online payment"),
            ("Người bệnh chọn chuyên khoa, bác sĩ, khung giờ, loại bảo hiểm rồi trả phí khám qua cổng thanh toán; đến viện thì khoản đã trả thành phiếu thu.", "Patients pick a specialty, doctor, time slot and insurance, then pay the consultation fee online; on arrival the payment becomes a receipt."),
            ("Lịch hẹn đã thanh toán, có khung giờ và bác sĩ; quầy tiếp đón không phải thu lại phí khám.", "A paid appointment with a doctor and slot; reception does not collect the fee again."),
            new Step[]
            {
                new(Manager, ("Khai chuyên khoa và bác sĩ", "Set up specialties and doctors"), ("Mỗi chuyên khoa gắn một dịch vụ khám (mức phí lấy theo giá dịch vụ đó). Gán chuyên khoa và ảnh cho từng bác sĩ.", "Each specialty is linked to a consultation service, whose price is the fee. Assign each doctor a specialty and a photo."), Specialties),
                new(Manager, ("Lập lịch khám", "Set schedules"), ("Khai ngày trong tuần, phòng, giờ bắt đầu – kết thúc. Độ dài khung và số người mỗi khung là cấu hình chung (mặc định 30 phút, 4 người). Ngày nghỉ và ngày lễ chặn đặt mới; trang báo số lịch đã đặt rơi vào ngày nghỉ để gọi báo người bệnh.", "Set weekdays, room, start and end times. Slot length and patients per slot are system settings (default 30 minutes, 4 patients). Days off and holidays block new bookings; the page reports how many existing bookings fall on them so patients can be called."), Schedules),
                new(Patient, ("Đặt lịch", "Book"), ("Trên web hoặc app: chọn chuyên khoa, chọn bác sĩ (có ảnh), chọn khung giờ; khung đủ người hiện Đã hết.", "On the web or app: choose a specialty, a doctor (with photo) and a slot; full slots show as Full."), Booking),
                new(Patient, ("Chọn bảo hiểm và thanh toán", "Choose insurance and pay"), ("Chọn BHYT (nhập số thẻ) hoặc bảo hiểm tư nhân (tên công ty, số hợp đồng), rồi thanh toán qua VNPay. Số tiền BHYT chi trả chỉ là ước tính, quầy kiểm tra thẻ khi đến.", "Choose public insurance (card number) or private insurance (insurer, policy number), then pay with VNPay. The insurance share shown is an estimate; reception checks the card on arrival."), Booking),
                new(Reception, ("Tiếp đón từ lịch hẹn", "Register from the appointment"), ("Tiếp đón từ lịch hẹn như thường lệ; khoản đã trả trực tuyến tự thành phiếu thu của hồ sơ (không gắn với ca của thu ngân nào).", "Register from the appointment as usual; the online payment becomes a receipt on the record automatically (not tied to any cashier's shift)."), Appointment, ReceptionCreate),
                new(Cashier, ("Đối soát và hoàn tiền", "Reconcile and refund"), ("Trang Thanh toán trực tuyến liệt kê giao dịch đã trả và đánh dấu khoản cần hoàn (lịch bị hủy, phiếu thu bị hủy, trả trùng). Hoàn tiền làm trên cổng thanh toán, rồi bấm Đã hoàn trên HIS.", "The Online payments page lists paid transactions and flags ones to refund (cancelled appointment, cancelled receipt, duplicate payment). Refund on the gateway, then mark it refunded in HIS."), OnlinePayments),
            }),

        new("tiep-don-tu-dong", ("Đặt lịch, lấy số và nhắc hẹn", "Booking, tickets and reminders"),
            ("Người bệnh đặt lịch trên trang công khai hoặc lấy số ở kiosk; quầy gọi số theo thứ tự.", "Patients book on a public page or take a ticket at the kiosk; the desk calls numbers in order."),
            ("Người bệnh có số chờ, lịch hẹn được nhắc trước một ngày nếu đã cấu hình tin nhắn.", "Patients get a queue number; appointments are reminded a day ahead if SMS is configured."),
            new Step[]
            {
                new(Patient, ("Đặt lịch trực tuyến", "Book online"), ("Nhập họ tên, điện thoại, ngày giờ và phòng khám. Chỉ mở khi đơn vị bật HIS_BOOKING_ENABLED.", "Enter name, phone, date, time and room. Only available when HIS_BOOKING_ENABLED is on."), Booking),
                new(Patient, ("Lấy số ở kiosk", "Take a ticket"), ("Chọn thường hoặc ưu tiên; có lịch hẹn thì nhập mã và số điện thoại. Chỉ mở khi bật HIS_KIOSK_ENABLED.", "Choose normal or priority; with an appointment enter its code and phone. Requires HIS_KIOSK_ENABLED."), Kiosk),
                new(Reception, ("Gọi số", "Call the number"), ("Nhập số quầy rồi Gọi số tiếp theo; số ưu tiên được gọi trước. Số hiện trên màn hình gọi số.", "Enter the desk number and call the next ticket; priority tickets come first and show on the queue display."), Tickets, QueueDisplay),
                new(Reception, ("Tiếp đón như thường lệ", "Register as usual"), ("Lập lượt khám cho người bệnh đã được gọi.", "Register the visit for the called patient."), ReceptionCreate, Appointment),
            }),

        new("may-xet-nghiem-cdha", ("Máy xét nghiệm và chẩn đoán hình ảnh", "Analyzers and imaging devices"),
            ("Nhãn mã vạch cho ống mẫu, máy trả kết quả về hệ thống, máy chụp lấy danh sách chỉ định.", "Barcoded tube labels, analyzers sending results, imaging devices reading the worklist."),
            ("Kết quả từ máy vào đúng chỉ định và chờ người duyệt; chưa duyệt thì bác sĩ chưa thấy là kết quả chính thức.", "Analyzer results land on the right order and wait for approval before they count."),
            new Step[]
            {
                new(Para, ("In nhãn ống mẫu", "Print tube labels"), ("Mở chỉ định xét nghiệm, bấm In nhãn ống mẫu, dán trước khi đưa vào máy.", "Open the lab order, print tube labels and stick them on before loading."), Lab),
                new(Para, ("Máy gửi kết quả", "The analyzer sends results"), ("Máy kết nối HL7 (MLLP) hoặc ASTM. Cần bật cổng và khai địa chỉ máy (docker-compose.analyzers.yml). Mỗi loại máy phải được kiểm thử trước khi dùng thật.", "Analyzers connect with HL7 (MLLP) or ASTM. Enable the ports and list the device addresses (docker-compose.analyzers.yml). Test each analyzer model before real use."), Lab),
                new(Para, ("Kiểm tra và duyệt", "Check and approve"), ("Đối chiếu trên màn hình nhập kết quả rồi duyệt.", "Verify on the result screen, then approve."), Lab),
                new(Para, ("Chụp và xem ảnh", "Acquire and view images"), ("Máy chụp lấy danh sách chỉ định qua DICOM Modality Worklist của máy chủ PACS (docker-compose.pacs.yml). Ở trang kết quả bấm Xem ảnh trên PACS.", "Modalities read the DICOM Modality Worklist from the PACS server (docker-compose.pacs.yml). Use the PACS link on the result page to view images."), Imaging),
            }),

        new("khang-sinh", ("Quản lý sử dụng kháng sinh", "Antibiotic stewardship"),
            ("Kháng sinh nhóm cần duyệt chỉ được cấp sau khi người khác duyệt.", "Restricted antibiotics are dispensed only after someone else approves."),
            ("Có chỉ định, người duyệt và số ngày điều trị theo từng thuốc.", "Indication, approver and days of therapy are recorded per drug."),
            new Step[]
            {
                new(Manager, ("Đánh dấu nhóm thuốc", "Classify drugs"), ("Ở danh mục thuốc chọn: cần duyệt hoặc theo dõi sử dụng. Hội đồng thuốc và điều trị quyết định danh sách.", "In the drug catalogue mark restricted or monitored. The drug and therapeutics committee decides the list."), Drugs),
                new(Doctor, ("Kê đơn kèm chỉ định", "Prescribe with an indication"), ("Kê thuốc cần duyệt phải ghi chỉ định vào ghi chú đơn.", "A restricted drug needs the indication in the prescription note."), Exam, Inpatient),
                new(Doctor, ("Duyệt hoặc từ chối", "Approve or reject"), ("Bác sĩ khác, dược sĩ hoặc ban giám đốc duyệt. Người kê không tự duyệt. Cấp cứu được cấp trước, duyệt sau.", "Another doctor, a pharmacist or management reviews; prescribers cannot approve their own. Emergencies are dispensed first and reviewed afterwards."), Antibiotic),
                new(Pharmacist, ("Cấp phát", "Dispense"), ("Đơn chưa được duyệt bị chặn khi cấp phát.", "Unapproved prescriptions are blocked at dispensing."), Pharmacy),
                new(Manager, ("Theo dõi sử dụng", "Monitor use"), ("Xem số ngày điều trị (DOT), số người bệnh, số lượng theo khoảng ngày.", "Review days of therapy, patients and quantities over a period."), AntibioticUse),
            }),

        new("truyen-mau", ("Truyền máu", "Blood transfusion"),
            ("Từ nhập túi máu đến kết thúc truyền, có đối chiếu hai người.", "From receiving a unit to ending the transfusion, with two-person checking."),
            ("Chỉ phát được túi còn hạn và hòa hợp; mỗi túi truyền một lần.", "Only unexpired, compatible units can be issued, each once."),
            new Step[]
            {
                new(Para, ("Nhập túi máu", "Receive units"), ("Mã túi, chế phẩm, nhóm, thể tích, hạn dùng.", "Unit code, component, group, volume and expiry."), BloodBank),
                new(Para, ("Ghi nhóm máu và phát", "Record group and issue"), ("Từ bệnh án mở Truyền máu, ghi kết quả định nhóm, chọn túi và kết quả phản ứng hòa hợp. Hệ thống không thay cho xét nghiệm hòa hợp.", "From the record open Transfusion, enter the typing result, choose a unit and the crossmatch result. The system does not replace crossmatching."), Inpatient),
                new(Nurse, ("Đối chiếu và truyền", "Check and transfuse"), ("Người thứ hai đối chiếu tại giường; ghi bắt đầu, kết thúc và phản ứng.", "A second person checks at the bedside; record start, end and reactions."), Inpatient),
            }),

        new("tiem-chung", ("Tiêm chủng", "Vaccination"),
            ("Khám sàng lọc, tiêm, hẹn mũi sau.", "Screening, injection and next-dose follow-up."),
            ("Mỗi mũi có lô, hạn dùng, người khám, người tiêm; danh sách đến hẹn để gọi nhắc.", "Each dose keeps lot, expiry, screener and vaccinator; a due list supports reminders."),
            new Step[]
            {
                new(Nurse, ("Khám sàng lọc", "Screen"), ("Tìm người bệnh, nhập vắc xin, mũi, lô, hạn và kết quả khám; chọn đủ điều kiện hoặc hoãn.", "Find the patient, enter vaccine, dose, lot, expiry and screening; mark fit or deferred."), Vaccination),
                new(Nurse, ("Ghi đã tiêm", "Record the injection"), ("Chỉ trong ngày khám sàng lọc; ghi vị trí và ngày hẹn mũi sau, theo dõi ít nhất 30 phút.", "Same day as screening; record site and next date, observe at least 30 minutes."), Vaccination),
                new(Nurse, ("Gọi người đến hẹn", "Follow up due doses"), ("Danh sách đến hẹn trong 14 ngày và quá hạn. Hệ thống không quản lý lịch tiêm chuẩn theo tuổi và không liên thông hệ thống tiêm chủng quốc gia.", "Doses due within 14 days and overdue. The system has no age-based schedule and no link to the national immunisation system."), Vaccination),
            }),

        new("thiet-bi", ("Thiết bị, tài sản", "Equipment and assets"),
            ("Theo dõi tình trạng, bảo dưỡng, hiệu chuẩn.", "Track condition, maintenance and calibration."),
            ("Thiết bị đến hạn được cảnh báo; lịch sử sửa chữa lưu theo từng máy.", "Due equipment raises an alert; each device keeps its history."),
            new Step[]
            {
                new(Manager, ("Khai thiết bị", "Register equipment"), ("Mã, khoa, số máy, chu kỳ và hạn bảo dưỡng, hiệu chuẩn.", "Code, department, serial, intervals and due dates."), Equipments),
                new(Manager, ("Ghi nhật ký", "Log events"), ("Bảo dưỡng, hiệu chuẩn tự dời hạn kế tiếp; báo hỏng, sửa xong, thanh lý đổi tình trạng.", "Maintenance and calibration move the next due date; breakdown, repair and retirement change the status."), Equipments),
                new(Manager, ("Xử lý cảnh báo", "Act on alerts"), ("Hệ thống cảnh báo thiết bị đến hạn trong 7 ngày.", "Devices due within 7 days raise an alert."), Alerts),
            }),

        new("canh-bao-xac-thuc", ("Cảnh báo sự cố và xác thực 2 lớp bắt buộc", "Incident alerts and mandatory two-factor sign-in"),
            ("Người quản trị biết sớm khi sao lưu lỗi, ổ đĩa đầy, tài khoản bị khóa; vai trò nhạy cảm phải dùng 2 lớp.", "Administrators learn early about failed backups, low disk and locked accounts; sensitive roles must use two factors."),
            ("Sự kiện được gửi qua email hoặc SMS đã cấu hình; khóa bí mật 2 lớp được mã hóa trong CSDL.", "Events go out by configured email or SMS; two-factor secrets are encrypted in the database."),
            new Step[]
            {
                new(Manager, ("Chọn vai trò bắt buộc", "Choose the roles"), ("Đặt HIS_2FA_ROLES trong .env. Người thuộc vai trò đó phải bật 2 lớp ngay khi đăng nhập.", "Set HIS_2FA_ROLES in .env. Users in those roles must set up two factors at sign-in."), TwoFactor, Users),
                new(Manager, ("Cấu hình kênh gửi", "Configure delivery"), ("Máy chủ thư (HIS_SMTP_*, HIS_ALERT_EMAILS) hoặc cổng SMS (HIS_SMS_*, HIS_ALERT_PHONES).", "Mail server (HIS_SMTP_*, HIS_ALERT_EMAILS) or SMS gateway (HIS_SMS_*, HIS_ALERT_PHONES)."), Alerts),
                new(Manager, ("Gửi thử và theo dõi", "Test and monitor"), ("Bấm Gửi thử; xem danh sách sự kiện và lần sao lưu gần nhất.", "Send a test message; review events and the last backup time."), Alerts),
            }),

        new("mau-bo-y-te", ("Giấy tờ và báo cáo theo mẫu Bộ Y tế", "Documents and reports on Ministry of Health templates"),
            ("Các giấy tờ có mẫu công bố được in theo mẫu đó, ghi rõ văn bản nguồn.", "Documents with a published template print in that layout with the source cited."),
            ("Đơn vị phải đối chiếu với mẫu đang dùng trước khi ký và nộp.", "Check against the templates your facility uses before signing or submitting."),
            new Step[]
            {
                new(Doctor, ("Giấy ra viện, tóm tắt bệnh án", "Discharge paper and summary"), ("Ở bệnh án nội trú bấm Giấy ra viện hoặc Tóm tắt hồ sơ bệnh án.", "On the inpatient record choose Discharge paper or Record summary."), Inpatient),
                new(Doctor, ("Biểu mẫu", "Record forms"), ("Hội chẩn, cam đoan, chuyển cơ sở, nghỉ hưởng BHXH, chứng sinh, báo tử. Trang in ghi văn bản nguồn; riêng giấy chứng sinh đối chiếu từ nguồn thứ cấp.", "Consultation, consent, referral, sick leave, birth and death. The print page cites the source; the birth certificate was checked against a secondary source only."), Inpatient, Exam),
                new(Manager, ("Biểu 14", "Form 14"), ("Bệnh tật, tử vong theo ICD-10 lấy từ chẩn đoán chính của hồ sơ kết thúc trong kỳ.", "Morbidity and mortality by ICD-10 from the primary diagnosis of encounters ended in the period."), Bieu14),
            }),
    };

    private static Chapter[] ExtensionChapters => new Chapter[]
    {
        new("tu-phuc-vu", ("Kiosk, đặt lịch và thiết bị cận lâm sàng", "Kiosk, booking and devices"),
            ("Trang công khai, số chờ tiếp đón, nhãn mẫu.", "Public pages, reception queue and sample labels."),
            new Section[]
            {
                new(("Kiosk lấy số", "Ticket kiosk"), new Text[] { ("Trang không cần đăng nhập, đặt ở sảnh; tắt theo mặc định.", "A page without sign-in for the lobby; off by default.") }, "kiosk", Kiosk),
                new(("Đặt lịch trực tuyến", "Online booking"), new Text[] { ("Mỗi số điện thoại tối đa 2 lịch đang chờ, đặt trước tối đa 30 ngày.", "At most 2 open bookings per phone, up to 30 days ahead.") }, "booking", Booking),
                new(("Chuyên khoa và bác sĩ", "Specialties and doctors"), new Text[]
                {
                    ("Thêm chuyên khoa và chọn dịch vụ khám làm mức phí; chuyên khoa ngừng dùng thì người bệnh không chọn được.", "Add specialties and pick the consultation service that sets the fee; inactive specialties cannot be chosen."),
                    ("Mỗi bác sĩ: một chuyên khoa và ảnh (JPG hoặc PNG, tối đa 2 MB). Chỉ dùng ảnh bác sĩ đã đồng ý đăng công khai.", "For each doctor: one specialty and a photo (JPG or PNG, up to 2 MB). Only use photos the doctor agreed to publish."),
                }, Link: Specialties),
                new(("Lịch khám bác sĩ", "Doctor schedules"), new Text[]
                {
                    ("Khai ca khám theo ngày trong tuần, phòng và giờ. Độ dài khung và số người mỗi khung đặt chung trong cấu hình (AppointmentSlotMinutes, AppointmentSlotCapacity).", "Define sessions by weekday, room and hours. Slot length and patients per slot are set globally (AppointmentSlotMinutes, AppointmentSlotCapacity)."),
                    ("Ngày nghỉ của một bác sĩ hoặc ngày lễ (bỏ trống bác sĩ) chặn đặt lịch mới; trang báo số lịch đã đặt bị ảnh hưởng.", "A doctor's day off, or a holiday (leave doctor empty), blocks new bookings; the page reports how many bookings are affected."),
                }, Link: Schedules),
                new(("Thanh toán trực tuyến", "Online payments"), new Text[]
                {
                    ("Thu ngân, kế toán, giám định và quản lý xem được. Giao dịch đã trả, mã giao dịch, số tiền, phiếu thu đã lập khi người bệnh đến.", "Cashiers, finance, insurance staff and managers can open it: paid transactions, reference, amount and the receipt created on arrival."),
                    ("Lịch chưa trả tiền vẫn giữ chỗ cho đến khi hủy. Cổng VNPay cần mã đơn vị và địa chỉ HTTPS công khai; chế độ giả lập chỉ để thử, không được bật khi dùng thật.", "Unpaid bookings hold their slot until cancelled. VNPay needs a merchant code and a public HTTPS address; the simulator is for testing only and must be off in real use."),
                }, Link: OnlinePayments),
                new(("Số chờ tiếp đón", "Reception queue"), new Text[] { ("Gọi số tiếp theo cho từng quầy; ưu tiên gọi trước.", "Call the next number per desk; priority first.") }, "ticket", Tickets),
                new(("Nhãn ống mẫu", "Tube labels"), new Text[] { ("Mã vạch Code 128 chứa số phiếu chỉ định, dùng để máy xét nghiệm trả kết quả đúng chỗ.", "A Code 128 barcode with the order number, so analyzer results return to the right order.") }, "labels"),
            }),

        new("chuyen-khoa", ("Chuyên khoa và quản lý", "Specialties and management"),
            ("Tiêm chủng, truyền máu, kháng sinh, thiết bị và biểu mẫu chuyên khoa ở mức cơ bản; không thay cho phần mềm chuyên khoa.", "Basic vaccination, transfusion, antibiotic, equipment and specialty forms; not a replacement for specialty software."),
            new Section[]
            {
                new(("Tiêm chủng", "Vaccination"), new Text[] { ("Chờ tiêm hôm nay và danh sách đến hẹn mũi sau.", "Today's queue and the next-dose list.") }, "vaccination", Vaccination),
                new(("Hồ sơ tiêm của người bệnh", "Patient vaccination record"), new Text[] { ("Khám sàng lọc, ghi đã tiêm, phản ứng, in xác nhận.", "Screening, injection, reactions and a printable statement.") }, "vaccination-patient"),
                new(("Kho máu", "Blood bank"), new Text[] { ("Túi còn hạn, sắp hết hạn được tô màu; hủy bỏ phải ghi lý do.", "Units near or past expiry are highlighted; discarding needs a reason.") }, "blood", BloodBank),
                new(("Truyền máu cho người bệnh", "Transfusing a patient"), new Text[] { ("Phát máu hòa hợp, đối chiếu hai người, ghi phản ứng.", "Issue compatible units, two-person check, record reactions.") }, "transfusion"),
                new(("Duyệt kháng sinh", "Antibiotic approval"), new Text[] { ("Danh sách chờ duyệt kèm chỉ định; từ chối phải ghi lý do.", "Pending requests with indications; rejection needs a reason.") }, "antibiotic", Antibiotic),
                new(("Thiết bị, tài sản", "Equipment and assets"), new Text[] { ("Lọc thiết bị sắp đến hạn; mở từng máy để ghi nhật ký.", "Filter devices coming due; open a device to log events.") }, "equipment", Equipments),
                new(("Biểu mẫu chuyên khoa", "Specialty forms"), new Text[] { ("Sản, nhi, y học cổ truyền, răng hàm mặt, dinh dưỡng, nhiễm khuẩn, khám từ xa. Đây là mẫu nội bộ của hệ thống.", "Obstetrics, paediatrics, traditional medicine, dentistry, nutrition, infection control, telemedicine. These are internal templates.") }, "specialty-forms"),
                new(("Cảnh báo lâm sàng", "Clinical alerts"), new Text[]
                {
                    ("Ngoài dị ứng, tương tác, chức năng thận: cảnh báo theo thai kỳ, trẻ em, người cao tuổi và kết quả xét nghiệm nguy kịch.", "Besides allergy, interaction and kidney function: pregnancy, children, older people and critical lab results."),
                    ("Danh sách quy tắc và ngưỡng là tối thiểu; người phụ trách chuyên môn phải duyệt trước khi dùng thật.", "The rules and thresholds are a minimum set; clinical leads must approve them before real use."),
                }),
            }),

        new("an-toan", ("Cảnh báo hệ thống và Biểu 14", "System alerts and Form 14"),
            ("Dành cho quản trị và ban giám đốc.", "For administrators and management."),
            new Section[]
            {
                new(("Cảnh báo hệ thống", "System alerts"), new Text[] { ("Sự kiện sao lưu lỗi, ổ đĩa, khóa tài khoản, truy cập khẩn cấp, thiết bị đến hạn. Nội dung gửi đi không chứa dữ liệu người bệnh.", "Backup, disk, lockout, emergency access and equipment events. Messages carry no patient data.") }, "alerts", Alerts),
                new(("Biểu 14 theo ICD-10", "Form 14 by ICD-10"), new Text[] { ("Chọn khoảng ngày rồi In; bật Hiện đủ mọi nhóm bệnh khi cần nộp đủ mẫu.", "Pick a date range and print; show all groups when the full form is needed.") }, "bieu14", Bieu14),
            }),
    };
}
