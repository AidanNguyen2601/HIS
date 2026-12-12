"""Kiểm thử end-to-end HIS qua HTTP: tiếp đón → khám → CLS → kê đơn → thanh toán → cấp phát; nội trú; XML BHYT."""
import re, sys, json
import requests
from bs4 import BeautifulSoup

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:5150"
PWD = "Abc@123"
fails = []
import datetime as _dt
Y = _dt.date.today().year

def check(cond, msg):
    print(("  OK  " if cond else "  FAIL") + " " + msg)
    if not cond: fails.append(msg)

class S:
    def __init__(self, user):
        self.s = requests.Session(); self.user = user
        r = self.s.get(BASE + "/Account/Login")
        r = self.post("/Account/Login", {"Username": user, "Password": PWD}, page="/Account/Login")
        assert "Đăng xuất" in r.text, f"login {user} failed"
    def token(self, html):
        m = re.search(r'name="__RequestVerificationToken" type="hidden" value="([^"]+)"', html)
        return m.group(1) if m else None
    def get(self, path):
        r = self.s.get(BASE + path); self.last = r; return r
    def post(self, path, data, page=None):
        html = self.s.get(BASE + (page or path)).text
        d = dict(data) if isinstance(data, dict) else list(data)
        tok = self.token(html)
        if isinstance(d, dict): d["__RequestVerificationToken"] = tok
        else: d.append(("__RequestVerificationToken", tok))
        r = self.s.post(BASE + path, data=d); self.last = r; return r

def alerts(html):
    soup = BeautifulSoup(html, "html.parser")
    return [a.get_text(" ", strip=True) for a in soup.select(".alert-danger, .alert-success, .validation-summary-errors")]

def enc_id_from(url):
    m = re.search(r"/(?:Ticket|Details)/(\d+)", url); return int(m.group(1)) if m else None

# ------------------------------------------------------------------ 1. Người bệnh thu phí ngoại trú
print("== 1. Thu phí ngoại trú")
rec = S("tiepdon")
html = rec.get("/Reception/Create").text
soup = BeautifulSoup(html, "html.parser")
room = soup.select_one("select[name=ExamRoomId] option")["value"]
svc = soup.select_one("select[name=ExamServiceId] option")["value"]
r = rec.post("/Reception/Create", {
    "Patient.Id": "0", "Patient.FullName": "Võ Thị Test", "Patient.DateOfBirth": "1990-04-15", "Patient.Gender": "2",
    "Patient.Ethnicity": "Kinh", "Patient.Phone": "0911000111", "Patient.Address": "1 Test, TP.HCM",
    "Category": "Fee", "ExamRoomId": room, "ExamServiceId": svc, "Reason": "Đau họng, sốt"}, page="/Reception/Create")
encA = enc_id_from(r.url)
check(encA is not None and "PHIẾU KHÁM BỆNH" in r.text, f"tiếp đón thu phí → hồ sơ {encA}")

# Lỗi thẻ BHYT sai định dạng phải giữ dữ liệu form
r = rec.post("/Reception/Create", {"Patient.Id": "0", "Patient.FullName": "Sai The", "Patient.DateOfBirth": "1980-01-01", "Patient.Gender": "1",
    "Category": "Bhyt", "CardNo": "XX123", "CardFacility": "79999", "CardTo": "2030-01-01", "ExamRoomId": room, "ExamServiceId": svc}, page="/Reception/Create")
check("không đúng định dạng" in r.text and 'value="Sai The"' in r.text, "thẻ BHYT sai → báo lỗi, giữ dữ liệu form")
check(rec.get("/Patients?q=Sai%20The").text.count("SAI THE") == 0, "lỗi tiếp đón → không lưu bệnh nhân (rollback)")

doc = S("bsnoi")
r = doc.post(f"/Encounter/Exam/{encA}", {"reason": "Đau họng", "history": "Sốt 2 ngày", "examination": "Họng đỏ", "mainIcd": "J02.9 – Viêm họng cấp", "diagnosisText": "Viêm họng cấp"}, page=f"/Encounter/Details/{encA}")
check("Đã lưu thông tin khám" in r.text, "bác sĩ lưu khám + ICD")
r = doc.post(f"/Encounter/Vitals/{encA}", {"Pulse": "88", "Temperature": "38.5", "Systolic": "120", "Diastolic": "80", "Weight": "55", "Height": "160"}, page=f"/Encounter/Details/{encA}")
check("Đã ghi sinh hiệu" in r.text, "ghi sinh hiệu (nhiệt độ có dấu thập phân)")
html = doc.get(f"/Encounter/Details/{encA}").text
soup = BeautifulSoup(html, "html.parser")
svcs = {l.get_text(" ", strip=True): l.select_one("input")["value"] for l in soup.select("label.svc-item")}
cbc = next(v for k, v in svcs.items() if "Tổng phân tích tế bào máu" in k)
crp = next(v for k, v in svcs.items() if "CRP" in k)
r = doc.post(f"/Encounter/Order/{encA}", [("serviceIds", cbc), ("serviceIds", crp), ("note", "")], page=f"/Encounter/Details/{encA}")
check("Đã tạo phiếu chỉ định" in r.text and "đóng tiền" in r.text, "chỉ định CBC + CRP, nhắc đóng tiền")

lab = S("xetnghiem")
html = lab.get("/Paraclinical?kind=lab").text
items = re.findall(r'/Paraclinical/Result/(\d+)', html)
check(len(items) >= 2 and "Chưa đóng tiền" in html, f"KTV xét nghiệm thấy {len(items)} chỉ định, trạng thái chưa đóng tiền")
item = items[0]
r = lab.post(f"/Paraclinical/Start/{item}", {}, page="/Paraclinical?kind=lab")
check("chưa đóng tiền" in r.text, "chặn thực hiện CLS khi người bệnh thu phí chưa đóng tiền")

cash = S("thungan")
html = cash.get(f"/Billing/Details/{encA}").text
ids = re.findall(r'name="chargeIds" value="(\d+)"', html)
r = cash.post(f"/Billing/Prepay/{encA}", [("chargeIds", i) for i in ids] + [("method", "Cash")], page=f"/Billing/Details/{encA}")
check("Đã thu" in r.text and "PHIẾU THU" in r.text, f"thu trước {len(ids)} dịch vụ CLS")

for it in items[:2]:
    html = lab.get(f"/Paraclinical/Result/{it}").text
    names = re.findall(r'name="values\[(\d+)\]"', html)
    vals = {f"values[{n}]": v for n, v in zip(names, ["12.5", "4.5", "130", "40", "250", "80"])}
    if len(names) == 1: vals = {f"values[{names[0]}]": "25"}
    vals["conclusion"] = "Bạch cầu tăng"; vals["approve"] = "true"
    r = lab.post(f"/Paraclinical/Result/{it}", vals, page=f"/Paraclinical/Result/{it}")
    check("Đã duyệt kết quả" in r.text, f"nhập & duyệt kết quả chỉ định {it} ({len(names)} chỉ số)")
html = doc.get(f"/Encounter/Details/{encA}?tab=orders").text
check("WBC" in html or "bạch cầu" in html.lower(), "bác sĩ xem kết quả, có cờ bất thường")
check("↑" in html, "cờ H (↑) cho chỉ số vượt ngưỡng")

html = doc.get(f"/Encounter/Details/{encA}?tab=rx").text
soup = BeautifulSoup(html, "html.parser")
opts = {o.get_text(): o["value"] for o in soup.select("#rxTable select option") if o["value"] != "0"}
para = next(v for k, v in opts.items() if k.startswith("Paracetamol 500mg"))
amox = next(v for k, v in opts.items() if k.startswith("Amoxicillin 500mg"))
r = doc.post(f"/Encounter/Prescribe/{encA}", {"lines[0].DrugId": para, "lines[0].Quantity": "10", "lines[0].Dosage": "Uống 1 viên khi sốt",
    "lines[1].DrugId": amox, "lines[1].Quantity": "14", "lines[1].Dosage": "Sáng 1, tối 1", "days": "7", "note": ""}, page=f"/Encounter/Details/{encA}")
check("Đã kê đơn thuốc" in r.text, "kê đơn ngoại trú")
r = doc.post(f"/Encounter/Finish/{encA}", {"result": "Improved", "dischargeType": "Normal", "conclusion": "Viêm họng cấp", "advice": "Tái khám sau 7 ngày"}, page=f"/Encounter/Details/{encA}")
check("Đã kết thúc khám" in r.text, "kết thúc khám")
r = doc.post(f"/Encounter/Order/{encA}", [("serviceIds", cbc)], page=f"/Encounter/Details/{encA}")
check("đã kết thúc" in r.text, "không chỉ định thêm sau khi kết thúc khám")

ph = S("duoc")
html = ph.get("/Pharmacy?type=out").text
check("Chờ người bệnh thanh toán" in html, "đơn ngoại trú chờ thanh toán trước khi cấp")
html = cash.get(f"/Billing/Details/{encA}").text
due = re.search(r'Còn phải thu</td><td class="num">([\d.]+)', html)
r = cash.post(f"/Billing/Settle/{encA}", {"method": "Cash"}, page=f"/Billing/Details/{encA}")
check("Đã quyết toán" in r.text, f"quyết toán ngoại trú thu phí (còn phải thu {due.group(1) if due else '?'})")
rx = re.findall(r'/Pharmacy/Dispense/(\d+)', ph.get("/Pharmacy?type=out").text)
r = ph.post(f"/Pharmacy/Dispense/{rx[0]}", {}, page="/Pharmacy?type=out")
check("Đã cấp phát" in r.text, "cấp phát đơn ngoại trú sau thanh toán (FEFO)")
r = doc.post(f"/Encounter/Prescribe/{encA}", {"lines[0].DrugId": para, "lines[0].Quantity": "1", "lines[0].Dosage": "x", "days": "1"}, page=f"/Encounter/Details/{encA}")
check("đã kết thúc" in r.text or "khóa" in r.text, "hồ sơ đã thanh toán bị khóa")

# ------------------------------------------------------------------ 2. Dị ứng
print("== 2. Cảnh báo dị ứng / tương tác")
html = rec.get("/Patients?q=TR%E1%BA%A6N%20TH%E1%BB%8A%20B%C3%8CNH").text
pidB = re.search(r'/Patients/Details/(\d+)', html).group(1)
html = rec.get(f"/Reception/Create?patientId={pidB}").text
r = rec.post("/Reception/Create", {"Patient.Id": pidB, "Patient.FullName": "Trần Thị Bình", "Patient.DateOfBirth": "1985-11-02", "Patient.Gender": "2",
    "Patient.IdentityNo": "079185004567", "Patient.Allergies": "Amoxicillin (nổi mề đay)",
    "Category": "Bhyt", "CardNo": "DN4797923456789", "CardFacility": "79024", "CardFrom": f"{Y}-01-01", "CardTo": f"{Y}-12-31", "IsRightRoute": "false",
    "ExamRoomId": room, "ExamServiceId": svc, "Reason": "Ho"}, page=f"/Reception/Create?patientId={pidB}")
encB = enc_id_from(r.url)
check(encB is not None, f"tiếp đón BHYT không đúng tuyến (ngoại trú) → {encB}")
doc.post(f"/Encounter/Exam/{encB}", {"mainIcd": "J20.9", "diagnosisText": "Viêm phế quản cấp"}, page=f"/Encounter/Details/{encB}")
aug = next(v for k, v in opts.items() if k.startswith("Augmentin"))
r = doc.post(f"/Encounter/Prescribe/{encB}", {"lines[0].DrugId": aug, "lines[0].Quantity": "10", "lines[0].Dosage": "Sáng 1 tối 1", "days": "5"}, page=f"/Encounter/Details/{encB}")
check("DỊ ỨNG" in r.text and "Tôi đã xem cảnh báo" in r.text, "cảnh báo dị ứng amoxicillin, giữ dòng thuốc")
check("Đã kê" not in r.text, "chưa lưu đơn khi chưa xác nhận")
doc.post(f"/Encounter/Finish/{encB}", {"result": "Improved", "dischargeType": "Normal"}, page=f"/Encounter/Details/{encB}")
html = cash.get(f"/Billing/Details/{encB}").text
check("Mức hưởng áp dụng</td><td class=\"num\">0%" in html, "ngoại trú không đúng tuyến → mức hưởng 0%")
cash.post(f"/Billing/Settle/{encB}", {"method": "Cash"}, page=f"/Billing/Details/{encB}")

# ------------------------------------------------------------------ 3. BHYT nội trú
print("== 3. BHYT → nội trú")
html = rec.get("/Patients?q=NGUY%E1%BB%84N%20V%C4%82N%20AN").text
pidC = re.search(r'/Patients/Details/(\d+)', html).group(1)
r = rec.post("/Reception/Create", {"Patient.Id": pidC, "Patient.FullName": "Nguyễn Văn An", "Patient.DateOfBirth": "1962-05-14", "Patient.Gender": "1",
    "Patient.IdentityNo": "079062001234", "Category": "Bhyt", "CardNo": "HT3797912345678", "CardFacility": "79999", "CardFrom": f"{Y}-01-01", "CardTo": f"{Y+1}-12-31",
    "IsRightRoute": "true", "ExamRoomId": room, "ExamServiceId": svc, "Reason": "Khó thở, sốt"}, page=f"/Reception/Create?patientId={pidC}")
encC = enc_id_from(r.url)
check(encC is not None, f"tiếp đón BHYT đúng tuyến HT3 → {encC}")
r = rec.post("/Reception/Create", {"Patient.Id": pidC, "Patient.FullName": "Nguyễn Văn An", "Patient.DateOfBirth": "1962-05-14", "Patient.Gender": "1",
    "Patient.IdentityNo": "079062001234", "Category": "Fee", "ExamRoomId": room, "ExamServiceId": svc}, page=f"/Reception/Create?patientId={pidC}")
check("chưa kết thúc" in r.text, "chặn tiếp đón trùng khi đang có lượt khám")
doc.post(f"/Encounter/Exam/{encC}", {"mainIcd": "J18.9", "secondaryIcds": "I10", "diagnosisText": "Viêm phổi / THA"}, page=f"/Encounter/Details/{encC}")
xq = next(v for k, v in svcs.items() if "X-quang ngực" in k)
doc.post(f"/Encounter/Order/{encC}", [("serviceIds", xq)], page=f"/Encounter/Details/{encC}")
html = doc.get(f"/Encounter/Details/{encC}").text
dept = BeautifulSoup(html, "html.parser").select_one("form[action*=Admit] select[name=departmentId] option")
nội = [o for o in BeautifulSoup(html, "html.parser").select("form[action*=Admit] select[name=departmentId] option") if "Nội" in o.text][0]["value"]
r = doc.post(f"/Encounter/Admit/{encC}", {"departmentId": nội, "reason": "Viêm phổi"}, page=f"/Encounter/Details/{encC}")
check("điều trị nội trú" in r.text, "chỉ định nhập viện khoa Nội")
bs = S("bsnoitru")
html = bs.get(f"/Encounter/Details/{encC}?tab=treatment").text
beds = BeautifulSoup(html, "html.parser").select("form[action*=AssignBed] select option")
r = bs.post(f"/Encounter/AssignBed/{encC}", {"bedId": beds[0]["value"]}, page=f"/Encounter/Details/{encC}")
check("Đã xếp giường" in r.text, f"xếp giường {beds[0].text[:12]}")
r = cash.post(f"/Billing/Deposit/{encC}", {"amount": "2000000", "method": "Cash"}, page=f"/Billing/Details/{encC}")
check("tạm ứng" in r.text, "thu tạm ứng 2.000.000")
cef = next(v for k, v in opts.items() if k.startswith("Ceftriaxon"))
nacl = next(v for k, v in opts.items() if k.startswith("Natri clorid"))
warf = next(v for k, v in opts.items() if k.startswith("Warfarin"))
asp = next(v for k, v in opts.items() if k.startswith("Aspirin"))
r = bs.post(f"/Encounter/Prescribe/{encC}", {"lines[0].DrugId": warf, "lines[0].Quantity": "1", "lines[0].Dosage": "1 viên tối",
    "lines[1].DrugId": asp, "lines[1].Quantity": "1", "lines[1].Dosage": "1 viên sáng", "days": "1"}, page=f"/Encounter/Details/{encC}")
check("Tương tác nghiêm trọng" in r.text, "cảnh báo tương tác Warfarin + Aspirin")
r = bs.post(f"/Encounter/Prescribe/{encC}", {"lines[0].DrugId": cef, "lines[0].Quantity": "2", "lines[0].Dosage": "Tiêm TM 1g x 2 lần",
    "lines[1].DrugId": nacl, "lines[1].Quantity": "2", "lines[1].Dosage": "Truyền TM XL giọt/phút", "days": "1"}, page=f"/Encounter/Details/{encC}")
check("Đã kê y lệnh thuốc" in r.text, "ra y lệnh thuốc nội trú")
r = bs.post(f"/Encounter/Note/{encC}", {"progress": "Tỉnh, sốt 38 độ, ran nổ đáy phổi phải", "orders": "Theo dõi M, T, HA 3 giờ/lần"}, page=f"/Encounter/Details/{encC}")
check("Đã ghi phiếu điều trị" in r.text, "ghi phiếu điều trị")
rxs = re.findall(r'/Pharmacy/Dispense/(\d+)', ph.get("/Pharmacy?type=in").text)
r = ph.post(f"/Pharmacy/Dispense/{rxs[0]}", {}, page="/Pharmacy?type=in")
check("Đã cấp phát" in r.text, "cấp phát y lệnh nội trú ngay")
r = bs.post(f"/Encounter/Discharge/{encC}", {"result": "Improved", "dischargeType": "Normal", "treatmentMethod": "Nội khoa"}, page=f"/Encounter/Details/{encC}")
check("chưa có kết quả" in r.text, "chặn ra viện khi còn CLS chưa có kết quả")
img = S("cdha")
it = re.findall(r'/Paraclinical/Result/(\d+)', img.get("/Paraclinical?kind=imaging").text)[0]
r = img.post(f"/Paraclinical/Result/{it}", {"resultText": "Đám mờ đáy phổi phải", "conclusion": "Viêm phổi thùy dưới phải", "approve": "true"}, page=f"/Paraclinical/Result/{it}")
check("Đã duyệt" in r.text, "CĐHA trả kết quả (BHYT không cần đóng tiền trước)")
r = bs.post(f"/Encounter/Discharge/{encC}", {"result": "Improved", "dischargeType": "Normal", "treatmentMethod": "Kháng sinh, truyền dịch", "conclusion": "Ổn định"}, page=f"/Encounter/Details/{encC}")
check("Đã cho ra viện" in r.text, "ra viện, tính ngày giường")
html = cash.get(f"/Billing/Details/{encC}").text
check("Ngày giường bệnh Nội khoa" in html, "bảng kê có ngày giường")
check("Mức hưởng áp dụng</td><td class=\"num\">95%" in html or "Mức hưởng áp dụng</td><td class=\"num\">100%" in html, "mức hưởng HT3 = 95% (hoặc 100% nếu chi phí thấp)")
check("Phải hoàn trả" in html, "tạm ứng lớn hơn phần NB trả → hoàn trả")
r = cash.post(f"/Billing/Settle/{encC}", {"method": "Cash"}, page=f"/Billing/Details/{encC}")
check("hoàn trả" in r.text.lower() and "PHIẾU CHI" in r.text, "quyết toán nội trú → phiếu chi hoàn ứng")
r = cash.post(f"/Billing/Unlock/{encC}", {"reason": "Kiểm tra mở khóa"}, page=f"/Billing/Details/{encC}")
check("Đã mở khóa" in r.text, "mở khóa hồ sơ đã quyết toán")
r = cash.post(f"/Billing/Settle/{encC}", {"method": "Cash"}, page=f"/Billing/Details/{encC}")
check("Đã quyết toán" in r.text, "quyết toán lại sau mở khóa")

# ------------------------------------------------------------------ 4. XML BHYT
print("== 4. XML giám định")
gd = S("giamdinh")
import datetime
t = datetime.date.today()
r = gd.post("/Insurance/Create", {"year": str(t.year), "month": str(t.month)}, page="/Insurance")
check("Đã tạo lô" in r.text and "XML1" in r.text and "XML3" in r.text, "tạo lô XML 130 (XML1, XML3…)")
bid = re.search(r'/Insurance/Download/(\d+)', r.text).group(1)
x = gd.get(f"/Insurance/Download/{bid}")
check(x.status_code == 200 and x.text.lstrip("\ufeff").startswith("<?xml") and "<GIAMDINHHS>" in x.text, "tải file GIAMDINHHS")
r = cash.post(f"/Billing/Unlock/{encC}", {"reason": "thử"}, page=f"/Billing/Details/{encC}")
check("lô XML" in r.text, "chặn mở khóa hồ sơ đã vào lô XML")

# ------------------------------------------------------------------ 5. Kho
print("== 5. Kho dược")
html = ph.get("/Pharmacy/Transfer").text
soup = BeautifulSoup(html, "html.parser")
drug = soup.select("#trTable select option")[1]["value"]
to = soup.select("select[name=toId] option")[0]["value"]
fr = soup.select_one("input[name=fromId]")["value"]
r = ph.post("/Pharmacy/Transfer", {"fromId": fr, "toId": to, "note": "test", "lines[0].DrugId": drug, "lines[0].Quantity": "10"}, page="/Pharmacy/Transfer")
check("Đã chuyển kho" in r.text, "chuyển kho FEFO")
html = ph.get("/Pharmacy/Receipt").text
soup = BeautifulSoup(html, "html.parser")
d = soup.select("#rcTable select option")[2]["value"]
sup = soup.select("select[name=supplierId] option")[1]["value"]
r = ph.post("/Pharmacy/Receipt", {"warehouseId": soup.select_one("select[name=warehouseId] option")["value"], "supplierId": sup, "invoiceNo": "HD9",
    "lines[0].DrugId": d, "lines[0].LotNo": "t1", "lines[0].ExpiryDate": "2020-01-01", "lines[0].Quantity": "100", "lines[0].UnitCost": "500"}, page="/Pharmacy/Receipt")
check("hạn dùng phải sau" in r.text and 'value="t1"' in r.text, "nhập lô hết hạn → báo lỗi, giữ dữ liệu")
r = ph.post("/Pharmacy/Receipt", {"warehouseId": soup.select_one("select[name=warehouseId] option")["value"], "supplierId": sup, "invoiceNo": "HD9",
    "lines[0].DrugId": d, "lines[0].LotNo": "t1", "lines[0].ExpiryDate": "2029-01-01", "lines[0].Quantity": "100", "lines[0].UnitCost": "500"}, page="/Pharmacy/Receipt")
check("Đã nhập kho" in r.text, "nhập kho nhà cung cấp")

# ------------------------------------------------------------------ 6. Mọi trang GET
print("== 6. Duyệt các trang (admin)")
ad = S("admin")
pages = ["/", "/Reception", "/Reception/Create", "/Patients", f"/Patients/Details/{pidC}", f"/Patients/Edit/{pidC}", "/Exam", "/Inpatient",
         f"/Encounter/Details/{encC}", f"/Encounter/PrintSummary/{encC}", f"/Encounter/Details/{encA}", "/Paraclinical?kind=lab", "/Paraclinical?kind=imaging&status=done",
         "/Paraclinical?kind=procedure", "/Pharmacy", "/Pharmacy?status=done", "/Pharmacy/Stock", "/Pharmacy/Stock?lowOnly=true", "/Pharmacy/Expiry", "/Pharmacy/Receipt",
         "/Pharmacy/Transfer", "/Pharmacy/Transactions", "/Billing", "/Billing?tab=prepay", "/Billing?tab=inpatient", "/Billing?tab=settled",
         f"/Billing/Details/{encC}", f"/Billing/Statement/{encC}", "/Billing/Cashbook", "/Insurance", f"/Insurance/Batch/{bid}",
         "/Reports/Revenue", "/Reports/Activity", "/Reports/Audit", "/Catalog/Departments", "/Catalog/EditDepartment/1", "/Catalog/Rooms", "/Catalog/EditRoom/1",
         "/Catalog/Beds", "/Catalog/EditBed/1", "/Catalog/Services", "/Catalog/EditService/6", "/Catalog/EditService/0", "/Catalog/Drugs", "/Catalog/EditDrug/1",
         "/Catalog/Interactions", "/Catalog/Suppliers", "/Catalog/EditSupplier/1", "/Catalog/Icd", "/Users", "/Users/Edit/1", "/Users/Edit/0", "/Account/ChangePassword"]
for pth in pages:
    r = ad.get(pth)
    ok = r.status_code == 200 and "Đã có lỗi xảy ra" not in r.text
    if not ok: check(False, f"GET {pth} → {r.status_code}")
check(True, f"{len(pages)} trang trả về 200")
for pth in re.findall(r'href="(/Encounter/Print(?:Order|Rx)/\d+|/Paraclinical/Print/\d+|/Billing/Receipt/\d+|/Pharmacy/Transaction/\d+|/Pharmacy/Lots\?[^"]+)"', ad.get(f"/Encounter/Details/{encA}").text + ad.get(f"/Billing/Details/{encC}").text + ad.get("/Pharmacy/Transactions").text + ad.get("/Pharmacy/Stock").text)[:20]:
    r = ad.get(pth.replace("&amp;", "&"))
    if r.status_code != 200: check(False, f"GET {pth} → {r.status_code}")
check(True, "trang in ấn")

# Phân quyền
r = rec.get("/Billing")
check("AccessDenied" in r.url or "không có quyền" in r.text, "tiếp đón không vào được thu ngân")
r = doc.get("/Users")
check("AccessDenied" in r.url, "bác sĩ không vào được quản trị người dùng")

print("\n" + ("TẤT CẢ ĐẠT" if not fails else f"{len(fails)} LỖI:\n - " + "\n - ".join(fails)))
sys.exit(1 if fails else 0)
