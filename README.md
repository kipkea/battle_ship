# Battleship 3D / 2D (Unity 6)

เกมเรือรบ **กติกาสากล (International Battleship Rules)** พัฒนาด้วย **Unity 6 (`6000.7.0f1`)** รองรับการสลับมุมมอง **2D / 3D**, เล่นได้ทั้งกับ **AI**, **เพื่อนผ่านอินเทอร์เน็ต (Online)**, **LAN / Direct IP**, และ **เครื่องเดียวกัน (Pass & Play)** พร้อมโปรแกรม **Admin Studio แยกต่างหาก** สำหรับแก้ไขฉากและรูปร่างเรือโดยยังคงกติกาสากลเดิม 100%

---

## ฟีเจอร์หลัก (Features)

- **กติกาสากล 100% (International Rules)**
  - กระดานมาตรฐานขนาด `10×10` (คอลัมน์ `A–J`, แถว `1–10`)
  - กองเรือมาตรฐาน 5 ลำ (รวม 17 ช่อง):
    1. **Carrier** (เรือบรรทุกเครื่องบิน) — `5 ช่อง`
    2. **Battleship** (เรือประจัญบาน) — `4 ช่อง`
    3. **Cruiser** (เรือลาดตระเวน) — `3 ช่อง`
    4. **Submarine** (เรือดำน้ำ) — `3 ช่อง`
    5. **Destroyer** (เรือพิฆาต) — `2 ช่อง`
  - วางเรือแนวนอน/แนวตั้ง ห้ามซ้อนทับหรือเกินขอบ ผลัดกันยิงฝ่ายละ 1 นัด แจ้งผล Hit / Miss / Sunk และชนะเมื่อจมเรือคู่ต่อสู้ครบทั้ง 5 ลำ
- **สลับมุมมอง 2D / 3D ได้ตลอดเวลา**
  - **3D Perspective Mode**: ทะเลมีคลื่นไหว, เรือลอยน้ำ, ลูกกระสุนวิถีโค้ง, เอฟเฟกต์น้ำกระจายและระเบิด, หมุนกล้องและซูมได้
  - **2D Top-Down Orthographic Mode**: มุมมองกระดานเรดาร์แบนชัดเจน อ่านพิกัดง่าย
- **โหมดการเล่นครบทุกแบบ**
  - **Single Player vs AI (3 ระดับ)**: `Easy` (สุ่มยิง), `Medium` (Hunt & Target), `Hard` (คำนวณความน่าจะเป็นของเรือที่เหลือ)
  - **Online Multiplayer (ผ่านอินเทอร์เน็ต)**: ใช้ WebSocket Relay (`ws://` / `wss://`) ไม่ต้อง Forward Port เราเตอร์ รองรับทั้ง **สร้างห้องรับรหัส 6 หลัก**, **เข้าร่วมด้วยรหัสห้อง**, และ **Quick Match (จับคู่อัตโนมัติ)**
  - **LAN / Direct IP Multiplayer**: สร้างห้อง (Host) และเข้าร่วม (Join) ด้วย IP & Port (ค่าเริ่มต้น `7777`)
  - **Pass & Play (Hotseat)**: เล่น 2 คนบนเครื่องเดียวกัน พร้อมหน้าจอสลับผู้เล่นเพื่อซ่อนกระดาน
- **โปรแกรม Admin แยกต่างหาก (Battleship Admin Studio)**
  - แยกออกจากตัวเกมหลักอย่างสมบูรณ์ (ไม่มีเมนู Admin ในตัวเกมของผู้เล่น)
  - **แก้ไขฉาก (Scene Editor)**: ธีมสำเร็จรูป (`Deep Ocean`, `Golden Sunset`, `Arctic Storm`, `Night Radar`, `Tropical Reef`), สีน้ำ/ท้องฟ้า/ขอบกระดาน/เส้นตาราง, แสงอาทิตย์, คลื่นทะเล, และเปิด/ปิด/สุ่มตำแหน่งเกาะ, ประภาคาร, ทุ่นลอยน้ำ, ก้อนเมฆ
  - **แก้ไขรูปร่างเรือ (Ship Shape Editor)**: ปรับสไตล์เรือ (`Modern`, `Classic`, `Submarine`, `Sci-Fi`, `Pirate`, และ **`Custom Voxel`** ที่ปั้นความสูงแต่ละช่องของเรือได้เอง), ทรงหัวเรือ, สีตัวเรือ/ดาดฟ้า/ลวดลาย, ป้อมปืน, หอบังคับการ, เสาเรดาร์ และปล่องควัน โดยล็อกความยาวเรือตามกติกาสากล (`5, 4, 3, 3, 2`)
  - ซิงก์ธีมฉากและรูปร่างเรือไปยังตัวเกมอัตโนมัติ และส่งต่อให้เพื่อนอัตโนมัติในโหมด Online / LAN

---

## โครงสร้างโปรเจกต์ (Project Structure)

```text
battle_ship/
├── Assets/
│   ├── Resources/                   # Custom Shaders (รวมในทุก Build เพื่อป้องกันหน้าจอสีชมพู)
│   ├── Scenes/
│   │   ├── BattleshipMain.unity     # ฉากตัวเกมหลัก (สำหรับผู้เล่น)
│   │   └── BattleshipAdmin.unity    # ฉากโปรแกรม Admin Studio (แยกต่างหาก)
│   └── Scripts/
│       ├── Admin/                   # ตัวควบคุมและ UI ของโปรแกรม Admin แยก
│       ├── Config/                  # AdminConfig & Shared JSON Storage
│       ├── Core/                    # กติกาสากล (BattleshipRules) และ AI 3 ระดับ
│       ├── Editor/                  # เมนูสร้างฉากและ Build แยก 2 โปรแกรมใน Unity Editor
│       ├── Game/                    # BattleshipGameManager
│       ├── Network/                 # LAN TCP & Online WebSocket Relay Client
│       ├── UI/                      # หน้าจอ UI ภาษาไทย/อังกฤษ
│       └── Visuals/                 # กล้อง 2D/3D, ตัวสร้างเรือ/ฉาก, MaterialFactory, เสียง
├── Server/
│   ├── relay_server.js              # Online WebSocket Relay Server (Pure Node.js ไม่มี dependency)
│   ├── package.json
│   └── Dockerfile
├── render.yaml                      # ไฟล์สำหรับ Deploy Relay Server ขึ้น Render.com ฟรี
└── .gitignore
```

---

## ความต้องการระบบ (Requirements)

- **Unity Editor**: `6000.7.0f1` (Unity 6) ขึ้นไป
- **Node.js**: `v18+` (เฉพาะกรณีรัน Online Relay Server เอง)

---

## วิธีเปิดและ Build โปรแกรม

### 1. เปิดใน Unity Editor
1. เปิด **Unity Hub** → กด **Add project from disk** แล้วเลือกโฟลเดอร์โปรเจกต์นี้
2. หากยังไม่มีฉาก ให้กดเมนูด้านบน: **`Battleship > Rebuild All Scenes (Game + Admin)`**
3. เปิด `Assets/Scenes/BattleshipMain.unity` แล้วกด **Play** เพื่อเล่นเกม (หรือเปิด `BattleshipAdmin.unity` เพื่อใช้งานโหมด Admin)

### 2. Build แยกเป็น 2 โปรแกรม Windows (`.exe`)
ใน Unity Editor กดเมนูด้านบน:
> **`Battleship > Build Standalone Windows Programs (Game + Admin)`**

ระบบจะสร้างโปรแกรมแยกกัน 2 ตัวในโฟลเดอร์ `Builds/`:
- `Builds/BattleshipGame/BattleshipGame.exe` — ตัวเกมสำหรับผู้เล่น (มีปุ่มออกจากเกม, ไม่มีส่วน Admin)
- `Builds/BattleshipAdmin/BattleshipAdmin.exe` — โปรแกรม Admin แยกต่างหาก (PIN เริ่มต้น: **`1234`**, เปลี่ยนรหัสได้ในโปรแกรม)

> **ไฟล์ Config กลาง**: ทั้ง 2 โปรแกรมอ่าน/เขียนไฟล์เดียวกันที่ `%LocalAppData%\Battleship3D\battleship_admin_config.json` เมื่อ Admin กด **Save** ตัวเกมจะอัปเดตฉากและรูปร่างเรือให้อัตโนมัติ

---

## วิธีเปิดเซิร์ฟเวอร์เล่นผ่านอินเทอร์เน็ต (Online Relay Server)

### วิธีที่ 1: Deploy ขึ้น Render.com ฟรี (แนะนำ)
1. Push โค้ดนี้ขึ้น GitHub
2. สร้าง **New Blueprint** หรือ **Web Service** บน [Render.com](https://render.com) โดยเชื่อมต่อกับ Repo นี้ (ใช้ไฟล์ `render.yaml` ที่มีอยู่ได้เลย)
3. นำ URL ที่ได้ (เช่น `wss://battleship-online-relay.onrender.com`) ไปกรอกในช่อง **Relay Server URL** ในหน้า **เล่นผ่านอินเทอร์เน็ต (Online)** ของตัวเกม

### วิธีที่ 2: รันบนเครื่องตัวเองเพื่อทดสอบ (หรือแชร์ผ่าน Tunnel)
```bash
node Server/relay_server.js
```
- ทดสอบในเครื่องใช้ URL: `ws://127.0.0.1:8765` (ตรวจสอบสถานะได้ที่ `http://localhost:8765/health`)
- หากต้องการแชร์ให้เพื่อนข้ามเน็ต สามารถใช้ `cloudflared tunnel --url http://localhost:8765` แล้วนำลิงก์ `wss://...` ไปใส่ในเกมได้เลย

---

## ปุ่มควบคุม (Controls)

| ปุ่ม / การกระทำ | หน้าที่ |
| :--- | :--- |
| **`V`** | สลับมุมมอง **2D / 3D** |
| **`R`** | หมุนเรือ (แนวนอน / แนวตั้ง) ระหว่างวางเรือ |
| **`Space`** | สุ่มวางเรือทั้ง 5 ลำอัตโนมัติ |
| **คลิกซ้าย** | วางเรือ (กระดานซ้าย) / ยิงเป้าหมาย (กระดานขวา) |
| **คลิกขวาค้าง + ลาก** | หมุนมุมกล้องในโหมด 3D |
| **Scroll ล้อเมาส์** | ซูมเข้า / ซูมออก |
