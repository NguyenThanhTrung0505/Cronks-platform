# Cronks · Web Portal

## Đăng nhập và khôi phục mật khẩu

Web xác thực qua API Gateway và gọi `GET /api/v1/auth/me` để nhận tài khoản và vai trò. Không có bộ chọn vai trò hay đăng nhập bằng tài khoản mẫu. Các tệp trong `src/mock` phục vụ kiểm thử các màn hình chưa tích hợp. Biến cũ `VITE_ENABLE_MOCK` không mở phiên đăng nhập.

### Chạy cùng Gateway

Dùng Node.js 24 và npm. Chạy `npm ci` trong từng thư mục `services/api-gateway`, `services/core-market-service` và `clients/web-portal`. Cả hai dịch vụ cần `DATABASE_URL` trỏ tới cùng một DB PostgreSQL/TimescaleDB đã khớp hợp đồng Prisma. Kiểm tra bằng `npx prisma db verify` trong Gateway. Nếu báo sai hợp đồng, trao đổi với nhóm DB trước khi thay đổi schema. Tệp `db/database.sql` trên develop và dữ liệu mẫu `db/database_data.sql` trên main không thay thế bước này.

1. Trong Gateway, đặt `.env` dựa trên `.env.example`. Dùng `PORT=3000`, `CORS_ORIGINS=http://localhost:5173`, `CORE_SERVICE_URL=http://localhost:3001` và khóa riêng cho `ACCESS_TOKEN_SECRET`. Đặt `PORT=3001` trong Core.
2. Tạo OAuth client loại Web application trong Google Auth Platform. Khai báo `http://localhost:5173/api/v1/auth/google/callback` làm Authorized redirect URI và đặt cùng giá trị cho `GOOGLE_CALLBACK_URL`. Đặt `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` tại Gateway. Trong Testing, thêm Gmail được phép ở Audience → Test users.
3. Để gửi OTP, cấu hình `EMAIL_USER` và `EMAIL_PASS` bằng hộp thư gửi và mật khẩu ứng dụng Gmail. Dùng một mật khẩu riêng cho tài khoản Cronks. Không đưa mật khẩu Gmail, khóa Google, OTP, token hoặc tệp .env vào Git hay biến VITE.
4. Trong ba terminal chạy `npm run dev` lần lượt ở Core, Gateway và Web. Mở `http://localhost:5173`. Vite chuyển tiếp `/api/v1` đến Gateway. Nếu đổi cổng Gateway, đặt `CRONKS_GATEWAY` trong shell chạy Vite. Ứng dụng luôn dùng `/api/v1` cùng nguồn. Môi trường thật cần HTTPS, `NODE_ENV=production`, cùng origin cho Web và `/api/v1` và SPA fallback cho `/login`, `/auth/callback`.

### Phiên và dữ liệu

- `POST /auth/web/login` dùng email hoặc username cùng mật khẩu. Google đi qua `GET /auth/google`, quay về Gateway rồi đến `/auth/callback` trên Web. `POST /auth/web/refresh` xoay cookie. `POST /auth/web/logout` thu hồi phiên. Các đường dẫn API này đều có tiền tố `/api/v1`. Các route nhận refresh token JSON dành cho client cũ vẫn hoạt động.
- Cookie refresh là HttpOnly, SameSite=Lax và giới hạn trong `/api/v1/auth/web`. Web chỉ giữ access token trong bộ nhớ. Khi tải lại trong cùng tab, Web kiểm tra lại phiên từ máy chủ. Không nhận vai trò hay token từ URL.
- Đăng ký và quên mật khẩu dùng OTP 6 chữ số gửi qua Gateway. Hồ sơ người chơi mới dùng giá trị mặc định của DB. Không tự cấp tiền, vật phẩm hay ô đất mẫu.
- Trang nông trại đọc `/game/state` và `/game/inventory/history`. Chợ, đơn và phần quản trị cần API nghiệp vụ. Các màn hình chưa nối API hiển thị trạng thái chờ. Không dùng dữ liệu giả thay cho API lỗi.

## Bản đồ trang và quyền

| Phạm vi | Trang |
| --- | --- |
| Chung | `/` về trang đầu theo phiên hoặc `/login`. Khách mở trang riêng sẽ quay lại đích nội bộ sau xác thực nếu có quyền. |
| Người chơi | `/market`, `/market/rewards`, `/market/orders`, `/market/listings`, `/market/cart`, `/market/offers`, `/market/trades`, `/market/sensors`, `/market/help` |
| Nông dân và Admin | `/dashboard` chuyển sang `/dashboard/sensors`. Các trang chung khác là `/admin/physical-plots`, `/admin/products`, `/admin/redemptions`. |
| Riêng Nông dân | `/dashboard/help` |
| Riêng Admin | `/admin`, `/admin/users`, `/admin/catalog`, `/admin/settings`, `/admin/help` |

Quyền ở `src/app/access.ts` áp dụng cho trang và menu. Tài khoản chỉ hợp lệ với status active và role player, farmer hoặc admin. Ngoài quyền trả 403, thiếu trang trả 404. Các tham số như `?plot=A-01` và `?order=CR-022` chỉ chọn trong dữ liệu đã lọc. Backend vẫn phải kiểm tra quyền từng API và từng đối tượng. Với BrowserRouter, máy chủ tệp tĩnh cần trả index.html cho URL giao diện khi truy cập trực tiếp hoặc F5. Giữ nguyên đường dẫn tài nguyên và API.

## OSD-19 · Giám sát vườn và xuất báo cáo

Đăng nhập Nông dân → Cảm biến hoặc mở `/dashboard/sensors`. Admin truy cập từ menu Cảm biến. Nông dân chỉ xem vườn được phân công. Người chơi dùng trang riêng `/market/sensors`.

1. Bấm tên vườn để tìm theo tên hoặc mã. Chọn A-01 để thử dữ liệu thay đổi, B-02 để xem số đo cũ và C-03 để thử khi chưa có dữ liệu. Mã trên URL `?plot=` chọn ID ô thật trong danh sách đã được lọc.
2. Chọn nhiệt độ, độ ẩm không khí, độ ẩm đất hoặc ánh sáng. Chỉ số pH và EC xuất hiện nếu Gateway trả về. Đổi giữa 1 giờ, 24 giờ và 7 ngày. Dùng chuột, chạm hoặc phím mũi tên để đọc từng mốc. Có thể phóng to, thoát bằng Escape.
3. Xem thấp nhất, trung bình cộng và cao nhất của các điểm hiển thị. Mốc đo dùng giờ Việt Nam. Trạng thái kết nối thiết bị và độ mới của từng chỉ số được hiển thị riêng. Giá trị 0 vẫn là một số đo.
4. Bấm **Xuất báo cáo** rồi chọn CSV (UTF-8 có BOM) hoặc JSON. Tệp chứa một vườn, một chỉ số và khoảng thời gian đang xem tại lúc mở hộp thoại. Mốc đo trong tệp dùng UTC. Cột Nguồn trong CSV, trường `source` trong JSON và tên tệp đều phân biệt `demo` (Web mô phỏng), `gateway_simulated` (Gateway có đánh dấu dữ liệu mô phỏng) và `gateway` (nhận từ Gateway, chưa xác nhận nguồn thiết bị). Web không xuất khi chuỗi trống, tải lỗi hoặc vườn ngoài quyền.
5. Mặc định Web tải lại sau 15 giây kể từ khi nhận xong phản hồi. Có nút tạm dừng, tiếp tục và làm mới thủ công. Web dừng hẹn giờ khi ẩn thẻ và hủy truy vấn cũ khi đổi bộ lọc. Đây là cơ chế lấy mẫu định kỳ. Nhóm chưa thống nhất kênh đẩy sự kiện trực tiếp.

### Tình trạng tích hợp sau OSD-10

OSD-10 đã có [bộ giả lập MQTT](../../services/iot-service/README.md) với chu kỳ phát mặc định 10 giây. Chạy bộ giả lập chỉ gửi tin lên broker. Web có chu kỳ tải riêng 15 giây và cần worker ghi số đo, API đọc số đo cùng quyền truy cập. Các vườn A-01, B-02, C-03 là dữ liệu cục bộ của Web. Các ô PLOT-A1, PLOT-A2, PLOT-B1 của bộ giả lập cần được gán cho tài khoản thử phía Backend.

Giả định đang đề nghị với nhóm là Gateway chỉ trả cờ công khai `simulated` kiểu boolean từ thông tin thiết bị. Web nhận cờ trên vườn, dữ liệu mới nhất, chuỗi lịch sử hoặc từng số đo. Nếu có cờ bật, Web gắn nhãn mô phỏng cho cả báo cáo. Không có cờ thì Web chỉ ghi nhận nguồn Gateway. Các trường này đang chờ xác nhận trong OpenAPI.

### Cần xác nhận với Gateway và IoT

Trong chế độ Gateway, `src/features/sensors/gateway.ts` tách các giả định tạm thời khỏi giao diện. Mọi URL dưới đây tính từ `VITE_API_BASE_URL`, dùng Bearer và nhận JSON có trường `data`. Cần xác nhận trên dịch vụ chạy thật trước khi đánh dấu hoàn tất tích hợp.

| GET | Dữ liệu Web dự kiến | Tình trạng ở mốc phát triển OSD-19 |
| --- | --- | --- |
| `/dashboard/farm` | `data.plots[]` có `id` ô thật, `code`, `name`, `farmerId`, `deviceStatus`, `virtualPlotId` | Đề xuất trong tài liệu nhóm. Chưa có schema. Danh sách ô có thể liên kết của người chơi không đại diện cho vườn được giao. |
| `/iot/plots/{plotId}/latest` | `data.physicalPlotId`, `data.virtualPlotId`, `data.readings[]` theo SensorReading | OpenAPI nháp 0.2.0 dùng ID ô ảo. [Tài liệu ánh xạ](../../services/iot-service/docs/plot-mapping.md) ghi nhận quyết định nghiệp vụ dùng ID ô thật. Cần xác nhận cách tra cứu cho nông dân khi ô thật chưa liên kết hoặc có nhiều ô ảo. |
| `/iot/plots/{plotId}/readings` | Bộ lọc `metric`, `from`, `to` ISO UTC và `bucket` lần lượt `1m`, `15m`, `1h`. Dữ liệu gồm hai ID như trên, `metric`, `readings[]` chứa `measuredAt`, `value`, `unit`. | Đề xuất, chờ chốt cấu trúc và cách tổng hợp. Web cần trọn chuỗi trong một phản hồi (tối đa 10.000 điểm). Có `nextCursor` sẽ chặn xuất một phần. |

- BE xác thực và kiểm tra quyền trên từng vườn. Xác nhận `deviceStatus` gồm `online`, `offline`, `error`, `disabled` và trạng thái chỉ số `live`, `stale`, `no_data` do máy chủ xác định. Web kiểm tra đơn vị, ID trả về, sắp xếp theo thời gian, giữ bản đầu khi trùng mốc trong một chuỗi và loại mốc ngoài phạm vi. Web kiểm tra giới hạn đo theo MQTT v1 trước khi hiển thị và xuất. Gateway cần trả một chuỗi đã xử lý theo từng vườn và chỉ số nếu có nhiều thiết bị cùng đo.
- Cần IoT ghi số đo vào TimescaleDB và Gateway trả dữ liệu cho tài khoản được phân công. Web không kết nối trực tiếp cơ sở dữ liệu hay thiết bị. Không dùng dữ liệu mô phỏng thay cho API bị lỗi. Nếu chỉ lịch sử chưa có, vẫn xem được số đo mới nhất.
- Để kiểm tra tích hợp, cấu hình Gateway, khởi động lại Vite và đăng nhập tài khoản thử do nhóm cấp. Đối chiếu một mốc thời gian và giá trị giữa phản hồi, biểu đồ và tệp. Thử thêm một vườn ngoài phạm vi để kiểm tra quyền phía máy chủ.

## OSD-26 · Chợ, giỏ hàng và đổi quà

Phần giao diện và kịch bản mẫu tiếp tục được kiểm tra trong Vitest. Cần API chợ và đổi thưởng trước khi mở giao dịch bằng tài khoản thật.

### Dữ liệu mẫu và phần tích hợp

- `src/features/market/model.ts` mô tả dữ liệu hiển thị và ý định từ người dùng. `src/mock/market.ts` mô phỏng xử lý một người chơi, áp dụng toàn bộ giỏ hoặc giữ nguyên khi có dòng lỗi. `src/mock/marketSession.ts` chỉ lưu bản mới sau khi kiểm tra phiên bản. Không dùng cơ chế đó để thay thế khóa, giao dịch cơ sở dữ liệu hay kiểm tra quyền trên máy chủ.
- Mẫu dùng mức phí bán 5%, tối đa 5 phần mỗi lần đổi và các sản phẩm đổi bằng Cronks. Cần nhận phí, giá, số dư, tồn, cấp, hạn mức theo tháng và chi phí vật phẩm từ Backend. Điểm, kho, mốc đơn hiển thị trong demo chỉ có giá trị trong thẻ thử.
- OpenAPI trên `develop` còn để `GET /market/listings`, `GET /products` và `GET /redemptions/me` ở trạng thái `tbd`. Gateway chưa có hợp đồng ghi tương ứng. Bản production giữ thông báo chờ kết nối. Khi nhóm chốt schema, sinh lại kiểu và ánh xạ phản hồi qua Gateway, không gửi số dư hoặc kết quả tính giá từ Web. Lệnh ghi cần khóa idempotency riêng cho mỗi ý định, giữ nguyên khi thử lại.
- Nhóm cần chốt cách thanh toán giỏ nhiều người bán, đề nghị giá hai chiều, phí, hết hạn, lịch sử, thông tin giao nhận, thẩm quyền theo lô và dữ liệu hoàn điểm. Mốc đóng gói đang là chi tiết của đơn đã duyệt trong demo. SQL có `packing` nhưng API chưa xác nhận enum này. Không tự gửi trạng thái lên máy chủ.
- Hình ảnh và tên người bán sử dụng lại dữ liệu mẫu. Màn chợ là thiết kế bổ sung theo phong cách Portal. Các màn đổi quà, theo dõi và duyệt đơn kế thừa giao diện P02–P08, A04, F10.

## Kiểm tra

Chạy `npm run lint`, `npm test`, `npm run build` trong Web. Sau khi đổi OpenAPI, chạy `npm run api:types`. Trong Gateway, đặt `CRONKS_TEST_DATABASE_URL` chỉ cho DB tạm `cronks_web_test` trên localhost, rồi chạy `node --import tsx --test --test-force-exit test/web-session.test.mjs`. Bài kiểm tra tạo tài khoản trong DB tạm, thay dịch vụ gửi thư và phản hồi từ Google bằng dữ liệu kiểm thử. Kiểm tra Google và nhận thư thật riêng sau khi cấu hình.
