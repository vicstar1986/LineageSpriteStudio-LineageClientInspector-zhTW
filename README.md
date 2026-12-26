# LineageClientInspector — 繁體中文修改版 (zh-TW Mod)

本分支 Fork 自 [joyjoyjoy8112-pixel/LineageSpriteStudio](https://github.com/joyjoyjoy8112-pixel/LineageSpriteStudio)，僅針對子專案 **`ClientInspector`（`LineageClientInspector`）** 進行介面中文化與瀏覽體驗優化，根目錄 `LineageSpriteStudio` 主程式維持原狀未修改。

## 本次修改內容
- **繁體中文化**：`ClientInspectorForm.cs` 與 `SprEditorPanel.cs` 介面、提示、搜尋狀態、編譯訊息與錯誤訊息繁體中文化，並修正 DB 備份／SQL 類型的下拉篩選比對。
- **編號群組清單**：新增最左側「編號群組」清單，將 `51-0.spr`～`51-47.spr` 等同編號動作檔合併顯示為 `51 (48)`，點選後右側清單即時顯示該群組。
- **即時篩選與容器篩選**：新增即時檔名／路徑／編號篩選列（輸入即篩選）與 `IDX/PAK` 容器下拉篩選。
- **分頁瀏覽**：清單預設每頁顯示 500 筆（可切換 `200` / `500` / `1000` / `2000` / `全部`），避免大量檔案造成捲動軸難拖曳。
- **複選功能**：支援多筆選取與批次操作（如批次匯出 SPR 影格）。

## 編譯方式
```powershell
cd ClientInspector
dotnet publish -c Release -r win-x64 --self-contained true
```

## 致謝與來源
原始程式版權與功勞歸屬於 [joyjoyjoy8112-pixel/LineageSpriteStudio](https://github.com/joyjoyjoy8112-pixel/LineageSpriteStudio)。若原作者對此分支有任何疑慮，或希望調整／移除，歡迎開 Issue 或直接聯繫告知。

---

## English Overview

This fork is based on [joyjoyjoy8112-pixel/LineageSpriteStudio](https://github.com/joyjoyjoy8112-pixel/LineageSpriteStudio). Only the **`ClientInspector` (`LineageClientInspector`)** subproject has been modified; the main `LineageSpriteStudio` project at the root remains untouched.

### Changes in This Fork
- **Traditional Chinese (zh-TW) Localization**: Translated UI labels, dialogs, search statuses, build logs, and error messages in `ClientInspectorForm.cs` and `SprEditorPanel.cs`, and fixed type filtering for DB backup / SQL entries.
- **Grouped Sprite List**: Added a left-hand group panel that groups action files such as `51-0.spr`–`51-47.spr` into `51 (48)` for faster browsing.
- **Quick Filter & Container Filter**: Added instant path/name/ID filtering and an `IDX/PAK` container dropdown filter.
- **Pagination**: Added paging to the main grid (default 500 rows per page; selectable `200` / `500` / `1000` / `2000` / `All`) for smoother scrolling with large client archives.
- **Multi-Select Support**: Enabled multi-row selection and batch actions (such as batch SPR frame export).

### Build
```powershell
cd ClientInspector
dotnet publish -c Release -r win-x64 --self-contained true
```

### Credits
All credit for the original software goes to [joyjoyjoy8112-pixel/LineageSpriteStudio](https://github.com/joyjoyjoy8112-pixel/LineageSpriteStudio). If the original author has any concerns or would like this fork adjusted or removed, please open an issue or reach out.

---

# Lineage Sprite Studio V2.3.4

리니지 1 클라이언트의 `Sprite00.idx/pak ~ Sprite15.idx/pak` 전체를 검색해서 특정 GFX의 동작 SPR을 자동으로 찾아 교체하는 Windows 도구입니다.

## V2.3.4 핵심 기능

- 선택한 IDX 하나만 보는 방식 제거
- Sprite00~Sprite15 전체 자동 검색
- `파일명 bytes 합계 % 16` 기준 실제 Sprite PAK 분배 검사
- `61-0.spr`, `61-1.spr` ... 각 동작을 실제 들어 있는 PAK에서 교체
- PNG 파일명에서 동작 번호/프레임 번호를 직접 읽어 잘못된 순서 삽입 방지
- 원본 SPR의 프레임 수와 새 PNG 프레임 수가 다르면 적용 중단
- 3.8 `LEGACY28` PAK은 전체 안전 재묶기 후 IDX offset/size 갱신
- 원본 SPR의 palette/RGB555, frame type, ZLIB 여부 유지
- 적용 직후 다시 추출해서 SHA-256 비교. 하나라도 다르면 성공 처리하지 않음
- 실패 시 IDX 복원 + PAK 원래 길이로 자동 rollback
- **원하는 SPR 추출**: 파일명을 검색하고 여러 SPR을 체크해서 선택 추출
- **SPR 전체 추출**: 모든 Sprite PAK의 SPR을 한 번에 추출
- 선택/전체 추출 결과를 하위 폴더 없이 `원본추출` 폴더 하나에 저장
- 0~100% 애니메이션 진행 바, 현재 작업, 처리 개수, 경과시간 표시

## SPR 원본 추출

### 원하는 SPR만 추출

1. 클라이언트 폴더를 선택합니다.
2. **원하는 SPR 추출**을 누릅니다.
3. `61-9.spr`처럼 정확한 파일명 또는 `61-`처럼 묶음 검색어를 입력합니다.
4. 원하는 항목을 체크하고 **선택한 SPR 추출**을 누릅니다.
5. 저장할 상위 위치를 고르면 그 아래 `원본추출` 폴더 하나에 저장됩니다.

### 전체 SPR 추출

1. 클라이언트 폴더를 선택합니다.
2. **SPR 전체 추출**을 누릅니다.
3. 저장할 상위 위치를 고르면 그 아래 `원본추출` 폴더 하나에 모두 저장됩니다.

같은 파일명이 여러 PAK에 있을 때만 파일명 뒤에 원본 IDX 이름을 붙여 충돌을 막습니다.
ZLIB SPR은 일반 SPR 데이터로 자동 해제되며, 원래 위치는 `SPR_MANIFEST.tsv`에서 확인할 수 있습니다.

## PNG 이름 규칙

예:

- `61-0Wframe_000.png`
- `61-0Wframe_001.png`
- `61-1Wframe_000.png`

즉 `GFX-동작번호 ... frame_프레임번호.png` 형식이면 됩니다.

## 사용 순서

1. 게임 클라이언트를 완전히 종료합니다.
2. 클라이언트 폴더를 선택합니다.
3. GFX 번호를 입력합니다. 기사 남자는 현재 확인 기준 61입니다.
4. 새 PNG 프레임 폴더를 선택합니다.
5. **GFX 전체 검색**을 누릅니다.
6. 원본 프레임 수와 새 PNG 수가 모두 맞는지 표에서 확인합니다.
7. **백업 후 클라이언트에 적용**을 누릅니다.
8. 프로그램이 적용 후 재추출/해시 검증까지 100% 완료한 뒤 게임을 실행합니다.

## 안전장치

적용 전 복구용 백업을 켜면 클라이언트 폴더 아래에 `SpriteStudio_Backup_날짜시간` 폴더가 만들어집니다.
PAK는 수백 MB라 통째로 복사하지 않고, IDX 원본과 각 PAK의 적용 전 길이를 기록합니다. 실패하면 프로그램이 자동으로 PAK를 원래 길이로 되돌리고 IDX를 복원합니다.
