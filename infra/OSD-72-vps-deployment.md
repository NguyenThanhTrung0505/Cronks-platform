# OSD-72 — VPS Sizing, Domain/SSL, Firewall & Secrets Runbook

> Trạng thái: **Template / Sẵn sàng triển khai** (nhóm chưa thuê VPS / chưa mua domain thật tại thời điểm 29/12/2026).

## 1. VPS Sizing (theo `docker-compose.yml` hiện tại)

| Thành phần | RAM ước tính (idle -> load) | Ghi chú |
| --- | --- | --- |
| PostgreSQL + TimescaleDB (`timescale/timescaledb:latest-pg16`) | ~0.5 – 1.5 GB | 1 DB duy nhất (`cronks_core` & `cronks_iot`) |
| Redis (`redis:7-alpine`) | ~0.2 – 0.5 GB | BullMQ job queue & cache |
| Mosquitto (`eclipse-mosquitto:2`) | ~0.05 – 0.1 GB | MQTT broker (IoT ingest) |
| ExpressJS (Gateway / Core / IoT Worker) | ~0.3 – 0.6 GB | Ports nội bộ 8080–8082 |
| Python FastAPI (AI Merchant) | ~0.3 – 0.6 GB | Port nội bộ 8083 |
| Ollama + Qwen 2.5:3B (quantized) | ~2.5 – 4.5 GB | Thành phần tốn RAM/CPU nhất |
| Reverse Proxy (Caddy) + OS | ~0.4 – 0.7 GB | HTTPS/TLS, logging |
| **Tổng (chạy Ollama chung VPS)** | **~4.3 – 8.5 GB** | Khuyến nghị **8 GB RAM / 4 vCPU / 60 GB+ SSD** |
| **Tổng (không chạy Ollama trên VPS chính)** | **~1.8 – 4.0 GB** | Đủ chạy trên **4 GB RAM / 2 vCPU / 40 GB SSD** |

### Phương án dự phòng nếu RAM VPS hẹp
1. **Tách node AI riêng:** VPS chính (4 GB RAM) chạy DB, Redis, Mosquitto, ExpressJS và FastAPI wrapper; Ollama + Qwen 2.5:3B đặt trên máy/server riêng có GPU và gọi qua `OLLAMA_BASE_URL` nội bộ/VPN.
2. **Fallback Gemini API:** Tắt container Ollama trên VPS chính, đặt `AI_PROVIDER=gemini` và điền `GEMINI_API_KEY` trong `.env` (ExpressJS vẫn giữ timeout `AI_TIMEOUT_MS=3000` và fallback thuật toán khi AI lỗi/chậm).

## 2. Domain & HTTPS/TLS

Khi có IP VPS và domain thật, trỏ bản ghi `A` về `<VPS_PUBLIC_IP>`:
- `api.<domain>` -> `api-gateway:8080`
- `<domain>` (hoặc `app.<domain>`) -> Web Dashboard & Marketplace (`web:80`)
- *(Tùy chọn)* `mqtt.<domain>` -> chỉ mở khi nền tảng IoT bên thứ ba yêu cầu kết nối TLS từ ngoài.

Reverse proxy mẫu nằm tại `infra/caddy/Caddyfile` (tự cấp/gia hạn chứng chỉ Let's Encrypt qua port 80/443).

## 3. Firewall trên VPS (Ubuntu — chạy trực tiếp trên server, không chạy trên Windows)

```bash
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp
# KHÔNG mở public các port nội bộ:
# - 5432 / 5433 (PostgreSQL/TimescaleDB)
# - 6379 (Redis)
# - 1883 / 9001 (Mosquitto MQTT/WS nội bộ)
# - 8081 / 8082 / 8083 (Core, IoT, AI nội bộ)
# - 11434 (Ollama)
# - 4010 (Prism Mock API)
sudo ufw enable
sudo ufw status verbose
```

> Lưu ý production: trong compose triển khai lên VPS, không bind port nội bộ ra `0.0.0.0` (dùng mạng Docker nội bộ `cronks-net` hoặc bind `127.0.0.1:` nếu cần SSH tunnel debug).

## 4. Quản lý Secrets trên VPS

```bash
cp .env.example .env
nano .env         # điền mật khẩu mạnh & secret thật, không commit file .env
chmod 600 .env    # chỉ owner được đọc/ghi
ls -la .env       # kiểm tra quyền: -rw-------
```
