// ====== Tuần 5: Dashboard Client ======
// Kết nối hub SignalR của Dashboard.Service và vẽ lại giao diện khi có số liệu mới.

const $ = id => document.getElementById(id);

const ACTIVITY_LABELS = { registered: "Đăng ký", cancelled: "Hủy", checkedin: "Check-in" };
const RETRY_MS = 3000;

// Hoạt động vừa nhận, dùng để làm nổi bật phần thay đổi ở lần vẽ kế tiếp.
let latestActivity = null;

// Tạo phần tử HTML. Luôn gán chữ bằng textContent (không dùng innerHTML) vì tên
// người tham dự do người dùng nhập, tránh bị chèn mã độc (XSS).
function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined) node.textContent = text;
    return node;
}

// ------ Vẽ giao diện ------

function renderTotals(events) {
    const sum = key => events.reduce((total, e) => total + e[key], 0);
    $("total-registered").textContent = sum("registered");
    $("total-cancelled").textContent = sum("cancelled");
    $("total-attending").textContent = sum("attending");
    $("total-checkedin").textContent = sum("checkedIn");
}

function createEventCard(e) {
    const card = el("article", "event");
    if (latestActivity?.eventId === e.eventId) card.classList.add("flash");
    card.append(el("h3", "", e.name));

    const numbers = el("p", "numbers");
    for (const [label, value] of [
        ["Đăng ký", e.registered], ["Hủy", e.cancelled],
        ["Đang tham dự", e.attending], ["Check-in", e.checkedIn]
    ]) {
        const item = el("span", "", label + " ");
        item.append(el("b", "", value));
        numbers.append(item);
    }

    // Có thể hủy sau khi đã check-in nên giới hạn tỉ lệ ở mức 100%.
    const percent = e.attending > 0
        ? Math.min(100, Math.round(e.checkedIn / e.attending * 100))
        : 0;
    const bar = el("progress");
    bar.max = 100;
    bar.value = percent;
    bar.setAttribute("aria-label", `Tỉ lệ check-in của ${e.name}`);

    card.append(numbers, bar, el("div", "rate", `Tỉ lệ check-in: ${percent}%`));
    return card;
}

function createActivityRow(a, isNew) {
    const row = el("li", isNew ? "flash" : "");
    const detail = el("div", "detail", a.participantName);
    detail.append(el("small", "", a.eventName));

    const time = el("time", "", new Date(a.at).toLocaleTimeString("vi-VN"));
    time.dateTime = a.at;

    row.append(el("span", `kind ${a.type}`, ACTIVITY_LABELS[a.type] ?? a.type), detail, time);
    return row;
}

function render(snapshot) {
    const { events, recent } = snapshot;

    renderTotals(events);
    $("events").replaceChildren(...events.map(createEventCard));
    $("events-empty").hidden = events.length > 0;

    $("activities").replaceChildren(
        ...recent.map((a, i) => createActivityRow(a, i === 0 && latestActivity !== null)));
    $("activities-empty").hidden = recent.length > 0;

    $("updated").textContent = "Cập nhật lúc " + new Date().toLocaleTimeString("vi-VN");
    latestActivity = null;
}

// ------ Kết nối SignalR ------

function setStatus(state, text) {
    $("status").className = "status " + state;
    $("status").textContent = text;
    $("refresh").disabled = state !== "connected";
}

const connection = new signalR.HubConnectionBuilder()
    .withUrl("/hubs/dashboard")
    // Mất kết nối thì thử lại mãi, mỗi 3 giây (mặc định SignalR bỏ cuộc sau 4 lần).
    .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => RETRY_MS })
    .build();

// Server gửi ActivityReceived trước, rồi tới StatsUpdated chứa toàn bộ số liệu.
connection.on("ActivityReceived", activity => { latestActivity = activity; });
connection.on("StatsUpdated", render);

// Khi nối lại, hub tự gửi StatsUpdated (OnConnectedAsync) nên không bị lệch số liệu.
connection.onreconnecting(() => setStatus("disconnected", "Mất kết nối, đang thử lại..."));
connection.onreconnected(() => setStatus("connected", "Đang cập nhật trực tiếp"));

$("refresh").addEventListener("click", async () => {
    try {
        render(await connection.invoke("GetStats"));
    } catch (err) {
        console.error("Không làm mới được số liệu:", err);
    }
});

// Lần kết nối đầu tiên không được SignalR tự thử lại nên phải tự làm.
async function start() {
    try {
        await connection.start();
        setStatus("connected", "Đang cập nhật trực tiếp");
    } catch (err) {
        console.error("Không kết nối được hub:", err);
        setStatus("disconnected", "Chưa kết nối được, đang thử lại...");
        setTimeout(start, RETRY_MS);
    }
}

start();
