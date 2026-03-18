using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace UsbDeviceInfoViewer;

public class MainForm : Form
{
    private readonly Button btnScan;
    private readonly Label lblStatus;
    private readonly ListBox lstDevices;
    private readonly TextBox txtDeviceId;
    private readonly ComboBox cboInfoType;
    private readonly TextBox txtInfoValue;

    private List<UsbDeviceInfo> _devices = new();

    public MainForm()
    {
        // Form settings
        Text = "USB Device Info Viewer";
        Size = new Size(800, 600);
        MinimumSize = new Size(600, 450);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);

        // === Top Panel ===
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
        };

        btnScan = new Button
        {
            Text = "장치 스캔",
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            Size = new Size(120, 32),
            Location = new Point(10, 9),
            FlatStyle = FlatStyle.System,
        };
        btnScan.Click += BtnScan_Click;

        lblStatus = new Label
        {
            Text = "스캔 버튼을 클릭하여 USB 장치를 검색하세요.",
            Font = new Font("Segoe UI", 9F),
            Location = new Point(140, 16),
            AutoSize = true,
            ForeColor = Color.Gray,
        };

        topPanel.Controls.Add(btnScan);
        topPanel.Controls.Add(lblStatus);

        // === Bottom Info Panel (GroupBox) ===
        var grpInfo = new GroupBox
        {
            Text = "장치 정보",
            Dock = DockStyle.Bottom,
            Height = 220,
            Font = new Font("Segoe UI", 9F),
        };

        var lblDeviceIdLabel = new Label
        {
            Text = "Device ID:",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Location = new Point(15, 28),
            AutoSize = true,
        };

        txtDeviceId = new TextBox
        {
            Location = new Point(120, 25),
            Width = 640,
            ReadOnly = true,
            BackColor = SystemColors.Window,
            Font = new Font("Consolas", 10F),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };

        var lblInfoTypeLabel = new Label
        {
            Text = "정보 선택:",
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Location = new Point(15, 58),
            AutoSize = true,
        };

        cboInfoType = new ComboBox
        {
            Location = new Point(120, 55),
            Width = 640,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9F),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
        };
        cboInfoType.SelectedIndexChanged += CboInfoType_SelectedIndexChanged;

        txtInfoValue = new TextBox
        {
            Location = new Point(15, 88),
            Width = 750,
            Height = 115,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window,
            Font = new Font("Consolas", 10F),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
        };

        grpInfo.Controls.Add(lblDeviceIdLabel);
        grpInfo.Controls.Add(txtDeviceId);
        grpInfo.Controls.Add(lblInfoTypeLabel);
        grpInfo.Controls.Add(cboInfoType);
        grpInfo.Controls.Add(txtInfoValue);

        // === Device ListBox (fills remaining space) ===
        lstDevices = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 10F),
            IntegralHeight = false,
        };
        lstDevices.SelectedIndexChanged += LstDevices_SelectedIndexChanged;

        // Add controls: Fill first, then docked panels
        Controls.Add(lstDevices);
        Controls.Add(grpInfo);
        Controls.Add(topPanel);

        // Populate combo box
        LoadInfoTypes();
    }

    private void LoadInfoTypes()
    {
        var infoTypes = new[]
        {
            "Instance ID",
            "Device Path",
            "Description",
            "Friendly Name",
            "Manufacturer",
            "Hardware IDs",
            "Compatible IDs",
            "Location",
            "Service",
            "Class",
            "Class GUID",
            "Driver",
            "Enumerator Name",
            "Physical Device Object Name",
        };

        foreach (var item in infoTypes)
            cboInfoType.Items.Add(item);

        cboInfoType.SelectedIndex = 0;
    }

    private async void BtnScan_Click(object? sender, EventArgs e)
    {
        lstDevices.Items.Clear();
        _devices.Clear();
        txtDeviceId.Clear();
        txtInfoValue.Clear();

        btnScan.Enabled = false;
        lblStatus.ForeColor = Color.Gray;
        lblStatus.Text = "스캔 중...";

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var devices = await Task.Run(() => SetupApi.EnumerateUsbDevices(), cts.Token);

            _devices = devices;

            if (devices.Count == 0)
            {
                lblStatus.ForeColor = Color.OrangeRed;
                lblStatus.Text = "USB 장치를 찾을 수 없습니다.";
            }
            else
            {
                lblStatus.ForeColor = Color.Green;
                lblStatus.Text = $"{devices.Count}개의 USB 장치를 찾았습니다.";

                foreach (var device in devices)
                    lstDevices.Items.Add(device.ToString());

                if (lstDevices.Items.Count > 0)
                    lstDevices.SelectedIndex = 0;
            }
        }
        catch (OperationCanceledException)
        {
            lblStatus.ForeColor = Color.OrangeRed;
            lblStatus.Text = "시간 초과 (5초) - 스캔 중지됨";
        }
        catch (Exception ex)
        {
            lblStatus.ForeColor = Color.Red;
            lblStatus.Text = $"오류: {ex.Message}";
        }
        finally
        {
            btnScan.Enabled = true;
        }
    }

    private void LstDevices_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (lstDevices.SelectedIndex < 0 || lstDevices.SelectedIndex >= _devices.Count)
        {
            txtDeviceId.Clear();
            txtInfoValue.Clear();
            return;
        }

        var device = _devices[lstDevices.SelectedIndex];
        txtDeviceId.Text = device.DeviceId;
        UpdateInfoValue();
    }

    private void CboInfoType_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateInfoValue();
    }

    private void UpdateInfoValue()
    {
        if (lstDevices.SelectedIndex < 0 || lstDevices.SelectedIndex >= _devices.Count)
            return;

        var device = _devices[lstDevices.SelectedIndex];
        string selectedType = cboInfoType.SelectedItem?.ToString() ?? "";

        if (device.Properties.TryGetValue(selectedType, out string? value) &&
            !string.IsNullOrEmpty(value))
        {
            txtInfoValue.Text = value;
        }
        else
        {
            txtInfoValue.Text = "(정보 없음)";
        }
    }
}
