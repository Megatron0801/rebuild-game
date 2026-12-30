"""Writes the mission plan as a spreadsheet for reading and review.

    python tools/mission_sheet.py OUTPUT.xlsx
"""
import json
import sys

from openpyxl import Workbook
from openpyxl.styles import Alignment, Font, PatternFill
from openpyxl.utils import get_column_letter

from check_missions import ROOT, load

E = json.loads((ROOT / "Content" / "economy.json").read_text(encoding="utf-8"))
REGIONS = {"green_valley": ("Green Valley", "DDE8CF"), "iron_district": ("Iron District", "D3DEE8"), "blue_coast": ("Blue Coast", "CFE9E8")}
TYPES = dict(clear="Enkaz temizleme", sort="Ayırma", recycle="Geri dönüşüm", restore="Restorasyon", haul="Taşıma", nature="Doğa onarımı", project="Büyük proje",
             road="Yol açma", repair="Altyapı onarımı", heritage="Tarihî onarım", crane="Vinç", production="Üretim", coast="Kıyı temizliği", drain="Su tahliyesi")
PLACES = dict(bakery="Fırın", corner_house="Köşe evi", repair_shop="Tamirhane", park="Park", street="Sokak", school="Okul", clinic="Klinik", market="Pazar", town_hall="Belediye",
              gate="Fabrika kapısı", yard="Yük sahası", foundry="Dökümhane", power="Santral", canteen="Yemekhane", warehouse="Depo", workers_row="İşçi evleri", recycling="Geri dönüşüm tesisi",
              canal="Kanal", bridge="Köprü", tunnel="Tünel", museum="Müze", beach="Kumsal", harbor="Liman", promenade="Sahil yolu", lighthouse="Deniz feneri", canals="Su kanalları",
              reef="Resif", fish_market="Balık pazarı", boatyard="Tersane", dunes="Kumullar", hotel="Otel", causeway="Deniz yolu", recycling_barge="Yüzer istasyon", islands="Adalar")
# The second and third star, by mission type. The first star is always finishing.
STARS = dict(clear=("Az hareketle bitir", "Hiçbir parçayı düşürme"), sort=("Hatasız ayır", "Bandı veya süreyi durdurmadan bitir"), recycle=("Boşa malzeme harcama", "Tek seferde işle"),
             restore=("Malzeme artır", "Gizli eşyayı bul"), haul=("En az seferle taşı", "Yükü sağlam ulaştır"), nature=("Boş alan bırakma", "Bir canlıyı geri getir"),
             project=("İşleri beklemeden sırala", "Bütün ek hedefleri bitir"), road=("Az taşımayla aç", "Çevreye zarar verme"), repair=("Yedek hat kur", "Fazla parça kullanma"),
             heritage=("Hiçbir parçayı çizme", "Bütün izleri bul"), crane=("Yükü sallamadan bırak", "Az hareketle yerleştir"), production=("Fire vermeden üret", "Hattı durdurma"),
             coast=("Su yükselmeden bitir", "Bütün canlıları kurtar"), drain=("Az kapak kullan", "Hiçbir yeri yeniden su basmasın"))
HEAD = ["No", "Bölge", "Görev", "Tür", "Yer", "Oyuncu ne yapar", "Oyuncunun kararı", "Yeni olan veya hikâye", "2. yıldız", "3. yıldız", "Süre (dk)", "Altın", "Malzeme"]
WIDTH = [6, 14, 22, 17, 18, 44, 40, 38, 28, 32, 10, 9, 10]


def main():
    book = Workbook()
    sheet = book.active
    sheet.title = "100 görev"
    sheet.append(HEAD)
    for m in load():
        n = m["no"] - 1
        gold = round(E["mission_gold"]["base"] * (1 + E["mission_gold"]["growth_per_mission"] * n), -1)
        stuff = round(E["mission_material"]["base"] * (1 + E["mission_material"]["growth_per_mission"] * n))
        name, colour = REGIONS[m["region"]]
        sheet.append([m["no"], name, m["title"], TYPES[m["type"]], PLACES[m["building"]], m["task"], m["decision"], m["new"], *STARS[m["type"]], m["minutes"], gold, stuff])
        for cell in sheet[sheet.max_row]:
            cell.alignment = Alignment(wrap_text=True, vertical="top")
        sheet.cell(sheet.max_row, 2).fill = PatternFill("solid", fgColor=colour)
        if m["type"] == "project":
            sheet.cell(sheet.max_row, 3).font = Font(bold=True)
    for i, width in enumerate(WIDTH, 1):
        sheet.column_dimensions[get_column_letter(i)].width = width
        cell = sheet.cell(1, i)
        cell.font, cell.fill = Font(bold=True, color="FFFFFF"), PatternFill("solid", fgColor="2F4A44")
        cell.alignment = Alignment(wrap_text=True, vertical="center")
    sheet.freeze_panes, sheet.auto_filter.ref = "D2", sheet.dimensions
    sheet.page_setup.orientation, sheet.page_setup.fitToWidth, sheet.page_setup.fitToHeight = "landscape", 1, 0
    sheet.sheet_properties.pageSetUpPr.fitToPage = True
    sheet.print_title_rows = "1:1"
    book.save(sys.argv[1])
    print(sheet.max_row - 1, "missions written")


if __name__ == "__main__":
    main()
