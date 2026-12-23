using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace CopypartyClient;

public class MainForm : Form
{
    private readonly TextBox _urlBox = new();
    private readonly TextBox _userBox = new();
    private readonly TextBox _passBox = new();
    private readonly Button _connectBtn = new();
    private readonly ListView _list = new();
    private readonly Label _status = new();
    private readonly Button _upBtn = new();
    private readonly Button _refreshBtn = new();
    private readonly Button _uploadBtn = new();
    private readonly Button _downloadBtn = new();
    private readonly Button _browserBtn = new();

    private HttpClient? _http;
    private string _baseUrl = "";
    private string _currentPath = "";
    private readonly Stack<string> _history = new();

    public MainForm()
    {
        Text = "Файлы сервера";
        Width = 1000;
        Height = 640;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);
        BackColor = SystemColors.Window;
        ForeColor = SystemColors.WindowText;

        var top = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 6, 8, 6), BackColor = SystemColors.Control };
        var lblUrl = new Label { Text = "Адрес:", AutoSize = true, Location = new Point(8, 12) };
        _urlBox = new TextBox { Location = new Point(60, 9), Width = 260, Text = "http://192.168.31.205:3923" };
        var lblUser = new Label { Text = "Логин:", AutoSize = true, Location = new Point(330, 12) };
        _userBox = new TextBox { Location = new Point(382, 9), Width = 90 };
        var lblPass = new Label { Text = "Пароль:", AutoSize = true, Location = new Point(480, 12) };
        _passBox = new TextBox { Location = new Point(535, 9), Width = 90, UseSystemPasswordChar = true };
        _connectBtn = new Button { Text = "Подключиться", Location = new Point(635, 7), Width = 110, Height = 26 };
        _connectBtn.Click += async (_, _) => await ConnectAsync();

        top.Controls.AddRange(new Control[] { lblUrl, _urlBox, lblUser, _userBox, lblPass, _passBox, _connectBtn });

        var bar = new Panel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(8, 4, 8, 4), BackColor = SystemColors.Control };
        _upBtn = new Button { Text = "↑ Вверх", Location = new Point(8, 3), Width = 80, Height = 26, Enabled = false };
        _refreshBtn = new Button { Text = "Обновить", Location = new Point(94, 3), Width = 90, Height = 26, Enabled = false };
        _uploadBtn = new Button { Text = "Загрузить...", Location = new Point(190, 3), Width = 100, Height = 26, Enabled = false };
        _downloadBtn = new Button { Text = "Скачать", Location = new Point(296, 3), Width = 90, Height = 26, Enabled = false };
        _browserBtn = new Button { Text = "Открыть в браузере", Location = new Point(392, 3), Width = 150, Height = 26, Enabled = false };

        _upBtn.Click += async (_, _) => { if (_history.Count > 0) { _currentPath = _history.Pop(); await LoadPathAsync(_currentPath); } };
        _refreshBtn.Click += async (_, _) => await LoadPathAsync(_currentPath);
        _uploadBtn.Click += async (_, _) => await UploadAsync();
        _downloadBtn.Click += async (_, _) => await DownloadSelectedAsync();
        _browserBtn.Click += (_, _) => { if (_http != null) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_baseUrl + "/") { UseShellExecute = true }); };

        bar.Controls.AddRange(new Control[] { _upBtn, _refreshBtn, _uploadBtn, _downloadBtn, _browserBtn });

        _list = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = false,
            HideSelection = false,
            MultiSelect = true,
            BackColor = SystemColors.Window,
            ForeColor = SystemColors.WindowText,
            BorderStyle = BorderStyle.FixedSingle
        };
        _list.Columns.Add("Имя", 520);
        _list.Columns.Add("Размер", 120);
        _list.Columns.Add("Тип", 120);
        _list.DoubleClick += async (_, _) => await ActivateSelectedAsync();
        _list.SelectedIndexChanged += (_, _) =>
        {
            _downloadBtn.Enabled = _list.SelectedItems.Count > 0 && _http != null;
        };

        _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 26,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(8, 0, 0, 0),
            BackColor = SystemColors.Control,
            ForeColor = SystemColors.ControlText,
            Text = "Не подключено"
        };

        Controls.Add(_list);
        Controls.Add(bar);
        Controls.Add(top);
        Controls.Add(_status);

        Load += async (_, _) => await ConnectAsync();
    }

    private HttpClient CreateClient(string url, string user, string pass)
    {
        var handler = new HttpClientHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri(url.TrimEnd('/') + "/"), Timeout = TimeSpan.FromMinutes(10) };
        if (!string.IsNullOrEmpty(user) || !string.IsNullOrEmpty(pass))
        {
            var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{pass}"));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", token);
        }
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CopypartyClient/1.0");
        return client;
    }

    private async Task ConnectAsync()
    {
        try
        {
            _baseUrl = _urlBox.Text.Trim();
            _http = CreateClient(_baseUrl, _userBox.Text.Trim(), _passBox.Text);
            _status.Text = "Подключение...";
            _connectBtn.Enabled = false;
            await LoadPathAsync("");
            _connectBtn.Enabled = true;
            _refreshBtn.Enabled = true;
            _browserBtn.Enabled = true;
            _uploadBtn.Enabled = true;
            _status.Text = "Подключено: " + _baseUrl;
        }
        catch (Exception ex)
        {
            _connectBtn.Enabled = true;
            MessageBox.Show(this, "Ошибка подключения:\n" + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _status.Text = "Ошибка подключения";
        }
    }

    private async Task LoadPathAsync(string path)
    {
        if (_http == null) return;
        try
        {
            _list.Items.Clear();
            _status.Text = "Загрузка списка...";

            var url = path.Trim('/');
            var req = url.Length > 0 ? $"?ls={Uri.EscapeDataString(url)}" : "?ls";
            var json = await _http.GetStringAsync(req);

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("dirs", out var dirs) && dirs.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in dirs.EnumerateArray()) AddDirItem(el);
            }
            if (root.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in files.EnumerateArray()) AddFileItem(el);
            }

            _currentPath = path;
            _upBtn.Enabled = !string.IsNullOrEmpty(path);
            _status.Text = $"Путь: /{path}  •  элементов: {_list.Items.Count}";
        }
        catch (Exception ex)
        {
            _status.Text = "Ошибка загрузки списка";
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void AddDirItem(JsonElement el)
    {
        string href = el.TryGetProperty("href", out var h) ? h.GetString() ?? "" : "";
        string name = href.TrimEnd('/');
        if (string.IsNullOrEmpty(name)) return;
        long size = el.TryGetProperty("sz", out var s) && s.TryGetInt64(out var sz) ? sz : 0;

        var item = new ListViewItem(name);
        item.SubItems.Add(FormatSize(size));
        item.SubItems.Add("Папка");
        item.Tag = true;
        _list.Items.Add(item);
    }

    private void AddFileItem(JsonElement el)
    {
        string name = el.TryGetProperty("href", out var h) ? h.GetString() ?? "" :
                      el.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        if (string.IsNullOrEmpty(name)) return;
        long size = el.TryGetProperty("sz", out var s) && s.TryGetInt64(out var sz) ? sz : 0;

        var item = new ListViewItem(name);
        item.SubItems.Add(FormatSize(size));
        item.SubItems.Add("Файл");
        item.Tag = false;
        _list.Items.Add(item);
    }

    private async Task ActivateSelectedAsync()
    {
        if (_list.SelectedItems.Count == 0) return;
        var item = _list.SelectedItems[0];
        bool isDir = item.Tag is bool b && b;
        string name = item.Text;

        if (isDir)
        {
            _history.Push(_currentPath);
            var newPath = string.IsNullOrEmpty(_currentPath) ? name : _currentPath + "/" + name;
            await LoadPathAsync(newPath);
        }
        else
        {
            await DownloadItemAsync(item);
        }
    }

    private async Task DownloadSelectedAsync()
    {
        foreach (ListViewItem item in _list.SelectedItems)
        {
            if (item.Tag is bool b && b) continue;
            await DownloadItemAsync(item);
        }
    }

    private static string EncodePath(string path)
    {
        return string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
    }

    private async Task DownloadItemAsync(ListViewItem item)
    {
        if (_http == null) return;
        try
        {
            var remotePath = string.IsNullOrEmpty(_currentPath) ? item.Text : _currentPath + "/" + item.Text;
            var url = EncodePath(remotePath);
            using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            using var sfd = new SaveFileDialog { FileName = item.Text, Filter = "Все файлы (*.*)|*.*" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            await using var fs = File.Create(sfd.FileName);
            await resp.Content.CopyToAsync(fs);
            _status.Text = "Скачано: " + item.Text;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task UploadAsync()
    {
        if (_http == null) return;
        using var ofd = new OpenFileDialog { Multiselect = true, Filter = "Все файлы (*.*)|*.*" };
        if (ofd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            foreach (var file in ofd.FileNames)
            {
                var name = Path.GetFileName(file);
                var target = string.IsNullOrEmpty(_currentPath) ? name : _currentPath + "/" + name;
                var url = EncodePath(target);

                using var content = new MultipartFormDataContent();
                using var fs = File.OpenRead(file);
                content.Add(new StreamContent(fs), "file", name);

                using var resp = await _http.PostAsync(url, content);
                resp.EnsureSuccessStatusCode();
            }
            _status.Text = "Загрузка завершена";
            await LoadPathAsync(_currentPath);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " Б";
        if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0") + " КБ";
        if (bytes < 1024 * 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("0.0") + " МБ";
        return (bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.00") + " ГБ";
    }
}
