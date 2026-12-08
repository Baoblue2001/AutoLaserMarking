using CamVisionClass;
using DocumentFormat.OpenXml.Drawing.Charts;

// PLC Connection
using FluentModbusPLC;
using Newtonsoft.Json;
using PlcCommunication;
using Protocol;
using SLTtechSoft.Class;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using WindowsFormsApp1;
using static SLTtechSoft.ModelTable;

namespace SLTtechSoft
{
    public partial class Form1 : Form
    {
        
        public Form1()
        {
            CheckLastProcessRunning(false);
            CheckFirstRun();
            InitializeComponent();
            CamPartNo = new int[NumberOfCamera];
            CamJigNo = new int[NumberOfCamera];
            IsCamRunContinous = new bool[NumberOfCamera];
            IsLiveCam = new bool[NumberOfCamera];
            DataWritePLC = new ushort[NumberWritePLC];
            DataWriteWPLC = new ushort[NumberWriteWPLC];
        }
     
        #region Check Last running proces
        private void CheckFirstRun()
        {

            DialogResult result = System.Windows.Forms.MessageBox.Show("Yes : Normal Machine Mode \nNo: Test Mode (No connect to PLC and Camera) \nCancel: Exit", "Mode Software", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                IsTestNoPLC = false;
                IsTestNoCam = new bool[] { false, false, false, false };

            }
            if (result == DialogResult.No)
            {
                IsTestNoPLC = true;
                IsTestNoCam = new bool[] { true, true, true, true };

            }
            if (result == DialogResult.Cancel)
            {
                this.Close();
                Environment.Exit(0);
            }
        }
        private void CheckLastProcessRunning(bool bShowMessage)
        {
            if (System.Diagnostics.Process.GetProcessesByName(System.Diagnostics.Process.GetCurrentProcess().ProcessName).Length > 1)
            {
                if (bShowMessage)
                {
                    System.Windows.Forms.MessageBox.Show("Another process is running, Please End last process", "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                this.Close();
                Environment.Exit(0);
            }
        }
        #endregion
        private void Form1_Load(object sender, EventArgs e)
        {
            InitializeVision();
            InitialDevice();
            InitialUI();

            InitializeLanguageSelector();
            AppLanguage savedLanguage = LanguageManager.Parse(Properties.Settings.Default.UiLanguage);
            ChangeLanguage(savedLanguage, false);
            InitialPrinter();
        }
        /// <summary>
        /// The context menu used to select the application language.Language selector
        /// </summary>
        private ContextMenuStrip _languageMenu;
        private PictureBox _languageFlag;
        private Label _languageCaption;
        private AppLanguage _currentLanguage = AppLanguage.Vietnamese;

        private void InitializeLanguageSelector()
        {
            if (pnLangue == null) return;

            pnLangue.Controls.Clear();
            pnLangue.BackgroundImage = null;
            pnLangue.BackColor = Color.FromArgb(214, 234, 248);
            pnLangue.Size = new System.Drawing.Size(170, 40);
            pnLangue.Cursor = Cursors.Hand;

            _languageFlag = new PictureBox
            {
                Name = "picCurrentLanguage",
                Location = new System.Drawing.Point(0, 0),
                Size = new System.Drawing.Size(60, 46),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };

            _languageCaption = new Label
            {
                Name = "lblCurrentLanguage",
                Location = new System.Drawing.Point(70, 0),
                Size = new System.Drawing.Size(106, 40),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold),
                ForeColor = Color.FromArgb(35, 45, 55),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };

            pnLangue.Controls.Add(_languageFlag);
            pnLangue.Controls.Add(_languageCaption);

            _languageMenu = new ContextMenuStrip
            {
                ImageScalingSize = new System.Drawing.Size(42, 28),
                Font = new System.Drawing.Font("Segoe UI", 10f)
            };

            AddLanguageMenuItem("Tiếng Việt", Properties.Resources.vietnam, AppLanguage.Vietnamese);
            AddLanguageMenuItem("English", Properties.Resources.English, AppLanguage.English);
            AddLanguageMenuItem("한국어", Properties.Resources.images, AppLanguage.Korean);

            pnLangue.Click += LanguageSelector_Click;
            _languageFlag.Click += LanguageSelector_Click;
            _languageCaption.Click += LanguageSelector_Click;
        }

        private void AddLanguageMenuItem(string caption, Image flag, AppLanguage language)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(caption)
            {
                Image = flag,
                Tag = language,
                ImageScaling = ToolStripItemImageScaling.SizeToFit
            };
            item.Click += (sender, e) => ChangeLanguage((AppLanguage)((ToolStripMenuItem)sender).Tag, true);
            _languageMenu.Items.Add(item);
        }

        private void LanguageSelector_Click(object sender, EventArgs e)
        {
            if (_languageMenu != null && pnLangue != null)
                _languageMenu.Show(pnLangue, new System.Drawing.Point(0, pnLangue.Height));
        }

        private void ChangeLanguage(AppLanguage language, bool save)
        {
            _currentLanguage = language;
            LanguageManager.Apply(this, language);

            if (_languageFlag != null)
            {
                switch (language)
                {
                    case AppLanguage.English:
                        _languageFlag.Image = Properties.Resources.English;
                        break;
                    case AppLanguage.Korean:
                        _languageFlag.Image = Properties.Resources.images;
                        break;
                    default:
                        _languageFlag.Image = Properties.Resources.vietnam;
                        break;
                }
            }

            if (_languageCaption != null)
                _languageCaption.Text = LanguageManager.GetLanguageName(language) + "  ▼";

            if (save)
            {
                try
                {
                    Properties.Settings.Default.UiLanguage = language.ToString();
                    Properties.Settings.Default.Save();
                }
                catch (Exception ex)
                {
                    WriteLogPC(LogType.Main, "Language", "Could not save language preference: " + ex.Message);
                }
            }
        }
        private void InitialDevice()
        {
            trd = new Thread(new ThreadStart(this.ThreadTask));
            trd.IsBackground = true;

            threadCam1 = new Thread(new ThreadStart(ThreadCam_Task1));
            threadCam1.IsBackground = true;

            Matrix220 = new SerialPort();
            InitialVariablePLC();
            
            InitialMes();
            // ErrorListContent1 = ReadErrorListContent(0);
            // ErrorListContent2 = ReadErrorListContent(1);
        }
        private void RefreshSizeForm()
        {

            if (formMain != null && IndexFormShowing == 0)
            {
                formMain.WindowState = FormWindowState.Normal;
                formMain.WindowState = FormWindowState.Maximized;
            }
            if (formModel != null && IndexFormShowing == 1)
            {
                formModel.WindowState = FormWindowState.Normal;
                formModel.WindowState = FormWindowState.Maximized;
            }
            if (formIO != null && IndexFormShowing == 2)
            {
                formIO.WindowState = FormWindowState.Normal;
                formIO.WindowState = FormWindowState.Maximized;
            }
            if (formOption != null && IndexFormShowing == 3)
            {
                formOption.WindowState = FormWindowState.Normal;
                formOption.WindowState = FormWindowState.Maximized;
            }

        }
      
        /// <summary>
        /// Menu Click
        /// </summary>
        private void Form1_SizeChanged(object sender, EventArgs e)
        {
            RefreshSizeForm();
        }
        private void btnMain_Click(object sender, EventArgs e)
        {
            Program.IsLoggedIn = false;
            if (IndexFormShowing != 0)
            {
                IndexFormShowing = 0;
                formMain.Show();
                formModel.Hide();
                formIO.Hide();
                formOption.Hide();
                btnMain.BackColor = TabControlBackColorON;
                btnModel.BackColor = TabControlBackColorOFF;
                btnIO.BackColor = TabControlBackColorOFF;
                btnOption.BackColor = TabControlBackColorOFF;

              
                formIO.timer1.Enabled = false;
            }
            formModel.IsliveCamModel = false;
            IsLiveCam = new bool[4];
            RefreshSizeForm();
        }
        private void btnModel_Click(object sender, EventArgs e)
        {

            //if (!Program.IsLoggedIn) FormLogin.ShowDialog();
            //if(Program.IsLoggedIn)
            //{
            IsLiveCam = new bool[4];
            if (IndexFormShowing != 1)
                {
                    IndexFormShowing = 1;
                    formMain.Hide();
                    formModel.Show();
                    formIO.Hide();
                    formOption.Hide();
                    btnMain.BackColor = TabControlBackColorOFF;
                    btnModel.BackColor = TabControlBackColorON;
                    btnIO.BackColor = TabControlBackColorOFF;
                    btnOption.BackColor = TabControlBackColorOFF;
               
                    formIO.timer1.Enabled = false;
                }

                RefreshSizeForm();
          // }
            
        }
        private void btnIO_Click(object sender, EventArgs e)
        {
            Program.IsLoggedIn = false;
            IsLiveCam = new bool[4];
            if (IndexFormShowing != 2)
            {
                IndexFormShowing = 2;
                formMain.Hide();
                formModel.Hide();
                formIO.Show();
                formOption.Hide();
                btnMain.BackColor = TabControlBackColorOFF;
                btnModel.BackColor = TabControlBackColorOFF;
                btnIO.BackColor = TabControlBackColorON;
                btnOption.BackColor = TabControlBackColorOFF;
            
                formIO.timer1.Enabled = true;
            }
            formModel.IsliveCamModel = false;
            RefreshSizeForm();
        }
        private void btnOption_Click(object sender, EventArgs e)
        {
            Program.IsLoggedIn = false;
            IsLiveCam = new bool[4];
            if (IndexFormShowing != 3)
            {
                IndexFormShowing = 3;
                formMain.Hide();
                formModel.Hide();
                formIO.Hide();
                formOption.Show();
                btnMain.BackColor = TabControlBackColorOFF;
                btnModel.BackColor = TabControlBackColorOFF;
                btnIO.BackColor = TabControlBackColorOFF;
                btnOption.BackColor = TabControlBackColorON;
                formModel.IsliveCamModel = false;
                formIO.timer1.Enabled = false;
            }
            RefreshSizeForm();
        }
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_closingConfirmed) return;

            DialogResult result = System.Windows.Forms.MessageBox.Show(
                "Do you want close this application?", "Close",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (result != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }

            _closingConfirmed = true;
            WriteLogPC(LogType.Main, "Shutdown", "Begin application shutdown.");

            // Stop new UI/timer work before asking background workers to leave their loops.
            _shutdownRequested = true;
            MachineMode = ModeMachine.Manual;
            try { timer1.Enabled = false; } catch { }
            try { if (formIO != null) formIO.timer1.Enabled = false; } catch { }
            IsLiveCam = new bool[NumberOfCamera];
            IsCamRunContinous = new bool[NumberOfCamera];
            lock (_laserSetupCaptureSync)
            {
                _pendingLaserSetupCapture = null;
                _pendingLaserSetupCaptureCamera = -1;
                _pendingLaserSetupCaptureAt = DateTime.MinValue;
            }

            // Never dispose Camera/VisionMaster while either worker can still be using it.
            if (!StopWorkerThreads())
            {
                // A PLC read/write or camera SDK call may still be finishing. Cancel this close
                // attempt and restore normal operation rather than disposing live resources.
                _shutdownRequested = false;
                _closingConfirmed = false;
                try { timer1.Enabled = true; } catch { }
                try { if (formIO != null) formIO.timer1.Enabled = IndexFormShowing == 2; } catch { }
                e.Cancel = true;
                WriteLogPC(LogType.Main, "Shutdown", "Shutdown cancelled: worker thread did not stop in time.");
                System.Windows.Forms.MessageBox.Show(
                    "The PLC or Camera worker is still running. The application was not closed to protect VisionMaster and Camera resources. Please wait a moment and close again.",
                    "Shutdown", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            WriteLogPC(LogType.Main, "Shutdown", "Worker threads stopped.");

            try { DisconnectPLC(0); } catch (Exception ex) { WriteLogPC(LogType.PLC, "Shutdown", ex.Message); }
            try { PrinterStop(false); } catch (Exception ex) { WriteLogPC(LogType.Main, "Shutdown Printer", ex.Message); }
            try { ScannerDisconnect(); } catch (Exception ex) { WriteLogPC(LogType.Main, "Shutdown Scanner", ex.Message); }

            // The editor may reference a runtime procedure. Release its bindings under the same
            // runtime lock used by VisionRun before disposing any procedure.
            try
            {
                RunWithVisionRuntimeLock(() => formModel?.CloseProcedureEditorForShutdown());
                formMain?.ReleaseVisionMasterBindings();
                DestroyCamera();
                WriteLogPC(LogType.Vision, "Shutdown", "Camera and VisionMaster resources released.");
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Vision, "Shutdown", "Vision cleanup error: " + ex);
            }

            try { formMain?.StopDashboardTimer(); } catch { }
            CloseEmbeddedForm(formIO);
            CloseEmbeddedForm(formOption);
            CloseEmbeddedForm(formModel);
            CloseEmbeddedForm(formMain);
            DisposeAllDevice();
            WriteLogPC(LogType.Main, "Shutdown", "Application shutdown cleanup completed.");
        }

        private static void CloseEmbeddedForm(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try { form.Hide(); } catch { }
            try { form.Dispose(); } catch { }
        }
        private bool StopWorkerThreads()
        {
            _shutdownRequested = true;

            bool cameraStopped = true;
            bool plcStopped = true;

            try
            {
                if (threadCam1 != null && threadCam1.IsAlive && Thread.CurrentThread != threadCam1)
                    cameraStopped = threadCam1.Join(5000);
            }
            catch (Exception ex)
            {
                cameraStopped = false;
                WriteLogPC(LogType.Vision, "Shutdown Camera Thread", ex.ToString());
            }

            try
            {
                if (trd != null && trd.IsAlive && Thread.CurrentThread != trd)
                    plcStopped = trd.Join(5000);
            }
            catch (Exception ex)
            {
                plcStopped = false;
                WriteLogPC(LogType.PLC, "Shutdown PLC Thread", ex.ToString());
            }

            WriteLogPC(LogType.Main, "Shutdown",
                "CameraThread=" + (cameraStopped ? "Stopped" : "Timeout") +
                ", PLCThread=" + (plcStopped ? "Stopped" : "Timeout"));

            return cameraStopped && plcStopped;
        }
        public void RunWithVisionRuntimeLock(Action action)
        {
            if (action == null) return;
            lock (_visionRuntimeSync) action();
        }
        public T RunWithVisionRuntimeLock<T>(Func<T> action)
        {
            if (action == null) return default(T);
            lock (_visionRuntimeSync) return action();
        }
        private void DisposeAllDevice()
        {
            try { PLCDispose(0); } catch { }
            try { timer1.Enabled = false; } catch { }
            threadCam1 = null;
            trd = null;
        }
        private void InitialUI()
        {

            ListLabelCamConnected.Add(lbCam1Connected);
            ListLabelCamConnected.Add(lbCam2Connected);
            ListLabelCamConnected.Add(lbCam3Connected);
            ListLabelCamConnected.Add(lbCam4Connected);

            ListLabelAcqTimeCam.Add(lbAcqTimeCam1);
            ListLabelAcqTimeCam.Add(lbAcqTimeCam2);
            ListLabelAcqTimeCam.Add(lbAcqTimeCam3);
            ListLabelAcqTimeCam.Add(lbAcqTimeCam4);

            ListLabelVisionTimeCam.Add(lbVisionTimeCam1);
            ListLabelVisionTimeCam.Add(lbVisionTimeCam2);
            ListLabelVisionTimeCam.Add(lbVisionTimeCam3);
            ListLabelVisionTimeCam.Add(lbVisionTimeCam4);

            PanelCamStatus.Add(panelCam1);
            PanelCamStatus.Add(panelCam2);
            PanelCamStatus.Add(panelCam3);
            PanelCamStatus.Add(panelCam4);
            formIO = new FormIO();
            formIO.TopLevel = false;
            this.panel8.Controls.Add(formIO);

            formOption = new FormOption();
            formOption.TopLevel = false;
            this.panel8.Controls.Add(formOption);

            formModel = new Model();
            formModel.TopLevel = false;
            this.panel8.Controls.Add(formModel);

            formMain = new Main();
            formMain.TopLevel = false;
            this.panel8.Controls.Add(formMain);
            FormLogin = new Login();
            formOption.InitializeUI(this);
            formModel.InitializeUI(this);
            formIO.InitializeUI(this);
            formMain.InitializeUI(this);
            
            formIO.timer1.Enabled = false;

            IndexFormShowing = 0;
            formMain.Show();
            btnMain.BackColor = TabControlBackColorON;
            btnModel.BackColor = TabControlBackColorOFF;
            btnIO.BackColor = TabControlBackColorOFF;
            btnOption.BackColor = TabControlBackColorOFF;
            timer1.Enabled = true;
            if (formOption.Parameters.MES.MesEnabel)
                MES.ConnectTCP(formOption.Parameters.MES.HostIP, formOption.Parameters.MES.Port);
        }
        /// <summary>
        /// Thread PLC Communication
        /// </summary>
        #region PLC Communication
        private void InitialVariablePLC()
        {
            PLC.Read.InputBits.Add("Start");
            PLC.Read.InputBits.Add("Stop");
            PLC.Read.InputBits.Add("Reset");
            PLC.Read.InputBits.Add("EMG");

            PLC.Read.AutoBits.Add(PlcDic.Auto);
            PLC.Read.AutoBits.Add(PlcDic.Stop);
            PLC.Read.AutoBits.Add(PlcDic.ComFlash);
            PLC.Read.AutoBits.Add(PlcDic.ComOn);
            PLC.Read.AutoBits.Add(PlcDic.TriggerCam[0]);
            PLC.Read.AutoBits.Add(PlcDic.TriggerCam[1]);
            PLC.Read.AutoBits.Add(PlcDic.TriggerCam[2]);
            PLC.Read.AutoBits.Add(PlcDic.TriggerCam[3]);
            PLC.Read.AutoBits.Add(PlcDic.Trigger_ReadCode);
            PLC.Read.AutoBits.Add(PlcDic.DonePosCam1);
            PLC.Read.AutoBits.Add(PlcDic.LightOn[0]);
            PLC.Read.AutoBits.Add(PlcDic.LightOn[1]);
            PLC.Read.AutoBits.Add(PlcDic.LightOn[2]);
            PLC.Read.AutoBits.Add(PlcDic.LightOn[3]);
            PLC.Read.AutoBits.Add(PlcDic.MarkingCompleteConfirm);
            PLC.Read.AutoBits.Add(PlcDic.StartMarkingProcess);
            PLC.Read.AutoBits.Add(PlcDic.MarkingStartConfirm);
            PLC.Read.AutoBits.Add(PlcDic.MarkingOneDone);
            PLC.Read.AutoBits.Add(PlcDic.Require_CheckFiducial);
            PLC.Read.AutoBits.Add(PlcDic.StartCheckFiducial);
            PLC.Read.AutoBits.Add(PlcDic.Require_CheckCode);
            PLC.Read.AutoBits.Add(PlcDic.StartCheckCode);
            PLC.Read.AutoBits.Add(PlcDic.ScanImageTop);
            PLC.Read.AutoBits.Add(PlcDic.ScanImageBottom);
            PLC.Read.AutoBits.Add(PlcDic.CheckBottom);

            PLC.Read.WordUshorts.Add(PlcDic.ModelNo);
            PLC.Read.WordIntegers.Add(PlcDic.CurentPosX);
            PLC.Read.WordIntegers.Add(PlcDic.CurentPosY);

            //Write
            PLC.Write.AutoBits.Add(PlcDic.Auto);
            PLC.Write.AutoBits.Add(PlcDic.Stop);
            PLC.Write.AutoBits.Add(PlcDic.ComFlash);
            PLC.Write.AutoBits.Add(PlcDic.ComOn);
            PLC.Write.AutoBits.Add(PlcDic.FinishTrigger[0]);
            PLC.Write.AutoBits.Add(PlcDic.FinishTrigger[1]);
            PLC.Write.AutoBits.Add(PlcDic.FinishTrigger[2]);
            PLC.Write.AutoBits.Add(PlcDic.FinishTrigger[3]);
            PLC.Write.AutoBits.Add(PlcDic.ResultCam[0]);
            PLC.Write.AutoBits.Add(PlcDic.ResultCam[1]);
            PLC.Write.AutoBits.Add(PlcDic.ResultCam[2]);
            PLC.Write.AutoBits.Add(PlcDic.ResultCam[3]);
            PLC.Write.AutoBits.Add(PlcDic.LightOn[0]);
            PLC.Write.AutoBits.Add(PlcDic.LightOn[1]);
            PLC.Write.AutoBits.Add(PlcDic.LightOn[2]);
            PLC.Write.AutoBits.Add(PlcDic.LightOn[3]);
            PLC.Write.AutoBits.Add(PlcDic.WriteDataToPlcDone);
            PLC.Write.AutoBits.Add(PlcDic.MarkingStart);
            PLC.Write.AutoBits.Add(PlcDic.Restart_Marking);
            PLC.Write.AutoBits.Add(PlcDic.MarkingComplete);
            PLC.Write.AutoBits.Add(PlcDic.CheckFiducialOneDone);
            PLC.Write.AutoBits.Add(PlcDic.CheckFiducialALLDone);
            PLC.Write.AutoBits.Add(PlcDic.ResultFace_Corrrect);
            PLC.Write.AutoBits.Add(PlcDic.CheckCodeOneDone);
            PLC.Write.AutoBits.Add(PlcDic.CheckCodeALLDone);
            PLC.Write.AutoBits.Add(PlcDic.Result_Code_Exists);
            PLC.Write.AutoBits.Add(PlcDic.ScanImageTopDone);
            PLC.Write.AutoBits.Add(PlcDic.ScanImageBottomDone);

            PLC.Write.WordUshorts.Add(PlcDic.ModelNo);
            PLC.Write.WordIntegers.Add(PlcDic.MarkingPosX);
            PLC.Write.WordIntegers.Add(PlcDic.MarkingPosY);
            PLC.Write.WordIntegers.Add(PlcDic.CheckFiducial_PosX);
            PLC.Write.WordIntegers.Add(PlcDic.CheckFiducial_PosY);
            PLC.Write.WordIntegers.Add(PlcDic.CheckCode_PosX);
            PLC.Write.WordIntegers.Add(PlcDic.CheckCode_PosY);
        }
        private void ThreadTask()
        {
            while (!_shutdownRequested)
            {
                // In Test/Disconnected mode the old code was a tight busy-loop and could consume
                // an entire CPU core, starving WinForms/VisionMaster rendering.
                if (IsTestNoPLC || formOption == null || formOption.Parameters == null || PLCDevice == null || PLCDevice[0] == null || !PLCDevice[0].IsConnected)
                {
                    Thread.Sleep(5);
                    continue;
                }

                ReadDataPLC1();
                if (_shutdownRequested) break;

                AutoCheckFiducial();
                if (_shutdownRequested) break;

                AutoMarkingProcess();
                if (_shutdownRequested) break;

                AutoCheckCodeProcess();
                if (_shutdownRequested) break;

                AutoScanImage();
                if (_shutdownRequested) break;

                WriteDataPLC1();
            }
        }
        private void ReadDataPLC1()
        {
           // if (IsLiveCam[0]) return;
            StopwatchReadPLC = new Stopwatch();
            StopwatchReadPLC.Start();
            try
            {
                //int[] dataReadPlc123 = Fx5uPLC.ReadRegister(5000,60);
                ushort[] dataReadPlc123 = PLCDevice[0].ReadWords("7000", 2);
                ushort[] D7100 = PLCDevice[0].ReadWords("7100", 20);
                if (true)
                {
                    //if (dataReadPlc123[0] == 0) return;
                    //Auto
                    bool[] D7000 = WordConvert.UshortToBools(dataReadPlc123[0]);
                    bool[] D7001 = WordConvert.UshortToBools(dataReadPlc123[1]);
                    PLC.Read.AutoBits[PlcDic.ComOn] = D7000[0];
                    PLC.Read.AutoBits[PlcDic.ComFlash]  = D7000[1];
                    PLC.Read.AutoBits[PlcDic.TriggerCam[0]]  = D7000[2];
                    PLC.Read.AutoBits[PlcDic.StartMarkingProcess] = D7000[3];
                    PLC.Read.AutoBits[PlcDic.MarkingCompleteConfirm] = D7000[4];
                    PLC.Read.AutoBits[PlcDic.MarkingStartConfirm]  = D7000[5];
                    PLC.Read.AutoBits[PlcDic.MarkingOneDone] = D7000[6];
                    PLC.Read.AutoBits[PlcDic.ScanImageTop] = D7000[7];
                    PLC.Read.AutoBits[PlcDic.ScanImageBottom] = D7000[8];
                    PLC.Read.AutoBits[PlcDic.CheckBottom] = D7000[9];
                    PLC.Read.AutoBits[PlcDic.LightOn[0]]  = D7000[13];
                    PLC.Read.AutoBits[PlcDic.Require_CheckFiducial] = D7000[14];
                    PLC.Read.AutoBits[PlcDic.StartCheckFiducial] = D7000[15];

                    PLC.Read.AutoBits[PlcDic.Require_CheckCode] = D7001[2];
                    PLC.Read.AutoBits[PlcDic.StartCheckCode] = D7001[3];
                    //Word
                    PLC.Read.WordUshorts[PlcDic.ModelNo] = D7100[1];
                    PLC.Read.WordIntegers[PlcDic.CurentPosX] = WordConvert.USigned32Toint(D7100[10], D7100[11]);
                    PLC.Read.WordIntegers[PlcDic.CurentPosY] = WordConvert.USigned32Toint(D7100[12], D7100[13]);
                    //for (int i = 0; i < 14; i++)
                    //{
                    //    bool[] ThisBools = _WordConvert.WordTo16Bit(dataReadPlc123[14 + i]);
                    //    PLC.Read.AutoBits[PlcDic.ErrorWord1[i] = dataReadPlc123[14 + i];
                    //    for (int y = 0; y < 16; y++)
                    //    {
                    //        PLC.Read.AutoBits[PlcDic.ErrorList1[i * 16 + y] = ThisBools[y];
                    //    }
                    //}

                }
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "PLC", ex.ToString());
            }
            StopwatchReadPLC.Stop();
            TimeSpan ts = StopwatchReadPLC.Elapsed;
            TimeReadPLC = $"{ts.Seconds}.{PadLeftZeros(ts.Milliseconds, 3)}";
        }
        private void WriteDataPLC1()
        {
      
            StopwatchWritePLC = new Stopwatch();
            StopwatchWritePLC.Start();
            try
            {
                
                PLC.Write.AutoBits[PlcDic.ComOn] = true;
               
                DataWritePLC[0] = WordConvert.Bit16ToWord(
                    PLC.Write.AutoBits[PlcDic.ComOn],
                    PLC.Write.AutoBits[PlcDic.ComFlash],
                    PLC.Write.AutoBits[PlcDic.FinishTrigger[0]],
                    PLC.Write.AutoBits[PlcDic.ResultCam[0]],
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone],
                    PLC.Write.AutoBits[PlcDic.MarkingStart],
                    PLC.Write.AutoBits[PlcDic.Restart_Marking],
                    PLC.Write.AutoBits[PlcDic.MarkingComplete],
                    PLC.Write.AutoBits[PlcDic.ScanImageTopDone],
                    PLC.Write.AutoBits[PlcDic.ScanImageBottomDone],
                    false,
                    false,
                    false,
                    PLC.Write.AutoBits[PlcDic.LightOn[0]],
                    PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone],
                    PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone]
                );
                DataWritePLC[1] = WordConvert.Bit16ToWord(
                    PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect],
                    false,
                    PLC.Write.AutoBits[PlcDic.CheckCodeOneDone],
                    PLC.Write.AutoBits[PlcDic.CheckCodeALLDone],
                    PLC.Write.AutoBits[PlcDic.Result_Code_Exists],
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    false
                );
                PLCDevice[0].WriteWords("7500", DataWritePLC);

                //Word
                DataWriteWPLC[1] = PLC.Write.WordUshorts[PlcDic.ModelNo];
                DataWriteWPLC[10] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.MarkingPosX]).Upper;
                DataWriteWPLC[11] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.MarkingPosX]).Lowwer;
                DataWriteWPLC[12] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.MarkingPosY]).Upper;
                DataWriteWPLC[13] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.MarkingPosY]).Lowwer;
                DataWriteWPLC[14] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosX]).Upper;
                DataWriteWPLC[15] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosX]).Lowwer;
                DataWriteWPLC[16] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosY]).Upper;
                DataWriteWPLC[17] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosY]).Lowwer;
                DataWriteWPLC[18] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckCode_PosX]).Upper;
                DataWriteWPLC[19] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckCode_PosX]).Lowwer;
                DataWriteWPLC[20] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckCode_PosY]).Upper;
                DataWriteWPLC[21] = WordConvert.IntTo2Word(PLC.Write.WordIntegers[PlcDic.CheckCode_PosY]).Lowwer;
                PLCDevice[0].WriteWords("7600", DataWriteWPLC);
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "PLC", ex.ToString());
            }
            StopwatchWritePLC.Stop();
            TimeSpan ts2 = StopwatchWritePLC.Elapsed;
            TimeWritePLC = $"{ts2.Seconds}.{PadLeftZeros(ts2.Milliseconds, 3)}";
        }
        // Auto Scan state:
        // 0 = Idle, 1 = Waiting TOP capture/save, 10 = Waiting BOT capture/save,
        // 2 = Wait PLC request release after success, 3 = Wait PLC request release after failure.
        private int IndexProcessAutoScan = 0;
        private int _autoScanCaptureResult = 0; // 0 = pending, 1 = success, -1 = failed
        private string _autoScanError = "";
        private DateTime _pendingLaserSetupCaptureAt = DateTime.MinValue;

        public void AutoScanImage()
        {
            if (IsTestNoPLC) return;
            if (PLCDevice == null || PLCDevice[0] == null || !PLCDevice[0].IsConnected) return;
            // A scan changes the editor's active surface. Defer it while any process
            // is using the TOP/BOTTOM marking or Fiducial data.
            if (IndexProcessAutoScan == 0 &&
                ((AutoMarkingProcessIndex != 0 && AutoMarkingProcessIndex != 55) ||
                 (_autoCheckCodeState != 0 && _autoCheckCodeState != 60) ||
                 (_autoFiducialState != 0 && _autoFiducialState != 30)))
                return;

            bool requestTop = PLC.Read.AutoBits[PlcDic.ScanImageTop];
            bool requestBottom = PLC.Read.AutoBits[PlcDic.ScanImageBottom];

            // Fail a pending camera request if no frame arrives within five seconds.
            Action<Bitmap, int, int> timedOutCapture = null;
            lock (_laserSetupCaptureSync)
            {
                if (_pendingLaserSetupCapture != null &&
                    _pendingLaserSetupCaptureAt != DateTime.MinValue &&
                    (DateTime.Now - _pendingLaserSetupCaptureAt).TotalSeconds >= 5)
                {
                    timedOutCapture = _pendingLaserSetupCapture;
                    _pendingLaserSetupCapture = null;
                    _pendingLaserSetupCaptureCamera = -1;
                    _pendingLaserSetupCaptureAt = DateTime.MinValue;
                }
            }
            if (timedOutCapture != null)
                timedOutCapture(null, 0, 0);

            switch (IndexProcessAutoScan)
            {
                case 0:
                    // Accept one surface request at a time.
                    if (requestTop && !requestBottom)
                    {
                        PLC.Write.AutoBits[PlcDic.ScanImageTopDone] = false;
                        PLC.Write.AutoBits[PlcDic.ScanImageBottomDone] = false;
                        Interlocked.Exchange(ref _autoScanCaptureResult, 0);
                        _autoScanError = "";
                        IndexProcessAutoScan = 1;

                        Ui(() =>
                        {
                            try
                            {
                                if (formModel == null || formModel.laserSettingLayout == null)
                                    throw new InvalidOperationException("Laser Setting form is not initialized.");

                                formModel.laserSettingLayout.SwitchSurface(LaserSettingLayout.LaserSurface.Top);
                                if (!formModel.laserSettingLayout.ScanImageAuto((success, message) =>
                                {
                                    _autoScanError = message ?? "";
                                    Interlocked.Exchange(ref _autoScanCaptureResult, success ? 1 : -1);
                                }))
                                {
                                    _autoScanError = "Could not start TOP image scan.";
                                    Interlocked.Exchange(ref _autoScanCaptureResult, -1);
                                }
                            }
                            catch (Exception ex)
                            {
                                _autoScanError = ex.Message;
                                Interlocked.Exchange(ref _autoScanCaptureResult, -1);
                                WriteLogPC(LogType.Vision, "Auto Scan TOP", ex.ToString());
                            }
                        });
                    }
                    else if (requestBottom && !requestTop)
                    {
                        PLC.Write.AutoBits[PlcDic.ScanImageTopDone] = false;
                        PLC.Write.AutoBits[PlcDic.ScanImageBottomDone] = false;
                        Interlocked.Exchange(ref _autoScanCaptureResult, 0);
                        _autoScanError = "";
                        IndexProcessAutoScan = 10;

                        Ui(() =>
                        {
                            try
                            {
                                if (formModel == null || formModel.laserSettingLayout == null)
                                    throw new InvalidOperationException("Laser Setting form is not initialized.");

                                formModel.laserSettingLayout.SwitchSurface(LaserSettingLayout.LaserSurface.Bot);
                                if (!formModel.laserSettingLayout.ScanImageAuto((success, message) =>
                                {
                                    _autoScanError = message ?? "";
                                    Interlocked.Exchange(ref _autoScanCaptureResult, success ? 1 : -1);
                                }))
                                {
                                    _autoScanError = "Could not start BOTTOM image scan.";
                                    Interlocked.Exchange(ref _autoScanCaptureResult, -1);
                                }
                            }
                            catch (Exception ex)
                            {
                                _autoScanError = ex.Message;
                                Interlocked.Exchange(ref _autoScanCaptureResult, -1);
                                WriteLogPC(LogType.Vision, "Auto Scan BOTTOM", ex.ToString());
                            }
                        });
                    }
                    break;

                case 1:
                case 10:
                    int captureResult = Interlocked.Exchange(ref _autoScanCaptureResult, 0);
                    if (captureResult == 1)
                    {
                        if (IndexProcessAutoScan == 1)
                            PLC.Write.AutoBits[PlcDic.ScanImageTopDone] = true;
                        else
                            PLC.Write.AutoBits[PlcDic.ScanImageBottomDone] = true;

                        WriteLogPC(LogType.Vision, "Auto Scan",
                            IndexProcessAutoScan == 1 ? "TOP image captured and saved successfully." : "BOTTOM image captured and saved successfully.");
                        IndexProcessAutoScan = 2;
                    }
                    else if (captureResult == -1)
                    {
                        PLC.Write.AutoBits[PlcDic.ScanImageTopDone] = false;
                        PLC.Write.AutoBits[PlcDic.ScanImageBottomDone] = false;
                        WriteLogPC(LogType.Vision, "Auto Scan",
                            "Scan failed: " + (string.IsNullOrWhiteSpace(_autoScanError) ? "Unknown capture/save error." : _autoScanError));
                        IndexProcessAutoScan = 3;
                    }
                    break;

                case 2:
                case 3:
                    // Hold the Done bit until PLC releases both request bits.
                    if (!requestTop && !requestBottom)
                    {
                        PLC.Write.AutoBits[PlcDic.ScanImageTopDone] = false;
                        PLC.Write.AutoBits[PlcDic.ScanImageBottomDone] = false;
                        IndexProcessAutoScan = 0;
                    }
                    break;
            }
        }
        private void Ui(Action action)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired) BeginInvoke(action); else action();
        }
        private void PLCUpdateConnectionState(bool connected)
        {
            lbPLCConected.BackColor = connected ? Color.Green : Color.IndianRed;
        }
        private void PLCAddLog(string message)
        {
            WriteLogPC(LogType.Main, $"PLC{1}", message);
        }
        public void ConnectPLC(int index)
        {
            try
            {
                if (IsTestNoPLC) return;
                if (!formOption.Parameters.PLC[index].Use) return;
                if (PLCDevice != null)
                    if (PLCDevice[index] != null)
                    {
                        if (PLCDevice[index].IsConnected)
                        {
                            PLCDevice[index].Disconnect();
                        }
                        PLCDevice[index].ConnectionChanged -= connected => Ui(() => PLCUpdateConnectionState(connected));
                        PLCDevice[index].Log -= message => Ui(() => PLCAddLog(message));
                        PLCDevice[index].Dispose();
                    }
                
                PlcParity sParity = (PlcParity)Enum.Parse(typeof(PlcParity), formOption.Parameters.PLC[index].Parity, true);
                PlcStopBits sStopBits = (PlcStopBits)Enum.Parse(typeof(PlcStopBits), formOption.Parameters.PLC[index].StopBits, true);

                switch (formOption.Parameters.PLC[index].Protocol)
                {
                    case Class.Protocol.Modbus:
                        {
                            if (formOption.Parameters.PLC[index].Mode == ModbusMode.Tcp)
                            {
                                PLCDevice[index] = PlcFactory.Create(new PlcConfig
                                {
                                    Protocol = PlcProtocol.ModbusTcp,
                                    IpAddress = formOption.Parameters.PLC[index].HostIP,
                                    Port = formOption.Parameters.PLC[index].Port,
                                    UnitId = 1,
                                    AutoReconnect = true,
                                    ReconnectInterval = 1000
                                });
                            }
                            else
                            {
                                PLCDevice[index] = PlcFactory.Create(new PlcConfig
                                {
                                    Protocol = PlcProtocol.ModbusRtu,
                                    ComPort = formOption.Parameters.PLC[index].PortName,
                                    BaudRate = formOption.Parameters.PLC[index].BaudRate,
                                    Parity = sParity,
                                    StopBits = sStopBits,
                                    UnitId = 1,
                                    AutoReconnect = true
                                });
                            }
                            break;
                        }
                    case Class.Protocol.XGT:
                        {
                            PLCDevice[index] = PlcFactory.Create(new PlcConfig
                            {
                                Protocol = PlcProtocol.LsXgtTcp,
                                IpAddress = formOption.Parameters.PLC[index].HostIP,
                                Port = 2004,
                                XgtCpuType = PlcXgtCpuType.XgbMk,
                                AutoReconnect = true
                            });
                            break;
                        }
                    case Class.Protocol.SLMP:
                        {
                            PLCDevice[index] = PlcFactory.Create(new PlcConfig
                            {
                                Protocol = PlcProtocol.MitsubishiSlmpTcp,
                                IpAddress = formOption.Parameters.PLC[index].HostIP,
                                Port = formOption.Parameters.PLC[index].Port,
                                XgtCpuType = PlcXgtCpuType.XgbMk,
                                AutoReconnect = true
                            });
                            break;
                        }
                    default:
                        {

                            break;
                        }
                }

                PLCDevice[index].ConnectionChanged += connected => Ui(() => PLCUpdateConnectionState(connected));
                PLCDevice[index].Log += message => Ui(() => PLCAddLog(message));

                PLCDevice[index].Connect();
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "PLC Connect", ex.ToString());
            }

        }
        public void DisconnectPLC(int index)
        {
            if (PLCDevice == null || index < 0 || index >= PLCDevice.Length) return;

            if (PLCDevice[index] != null)
            {
              if (PLCDevice[index].IsConnected)
                    PLCDevice[index].Disconnect();
            }
        }
        public void PLCDispose(int index)
        {
            if (PLCDevice == null || index < 0 || index >= PLCDevice.Length) return;

            if (PLCDevice[index] != null)
            {
                PLCDevice[index].Dispose();
            }
        }
        #endregion
        private void timer1_Tick(object sender, EventArgs e)
        {
            //CallModelAutoPLC();
            if (CountIntervalTimer1++ > 20)
            {
                if (formOption != null)
                {
                    if (formOption.Parameters != null)
                    {
                        if (formOption.Parameters.CommonPath != null)
                        {
                            DeleteOldFolderImage(formOption.Parameters.CommonPath,1);
                            //DeleteOldFolderImage(formOption.Parameters.CommonPath, 2);
                        }
                    }
                }
                RunContinueCam();
               
                CountIntervalTimer1 = 0;
            }
            InitialOneTimeTimer();
         ;
            if (!IsTestNoPLC)
            {
                //UpdateErrorListPLC1();
                //UpdateErrorListPLC2();
            }
           
            lbProcessStepNo.Text = ProcessIndex[2].ToString();
            lbProcessStepName.Text = ProcessStepName;

            lbTimeReadPLC.Text = TimeReadPLC;
            lbTimeWritePLC.Text = TimeWritePLC;
          
            if (CountCheckPLC_On++ > 5)
            {
                CountCheckPLC_On = 0;
                PLC.Write.AutoBits[PlcDic.ComFlash] = !PLC.Write.AutoBits[PlcDic.ComFlash];
            }
            //Hiển thị các trạng thái kết nối
            UpdateLabelStatus();
        }
        private List<Label> ListLabelCamConnected = new List<Label>();
        private List<Label> ListLabelAcqTimeCam = new List<Label>();
        private List<Label> ListLabelVisionTimeCam = new List<Label>();
        private void UpdateLabelStatus()
        {
            for (int i = 0; i < NumberOfCamera; i++)
            {
                if (_VisionSystem != null)
                {
                    if (_VisionSystem[i] != null)
                    {
                        if (_VisionSystem[i].CAM != null)
                        {
                            ListLabelCamConnected[i].BackColor = _VisionSystem[i].CAM.IsOpen ? Color.Green : Color.IndianRed;
                        }
                        ListLabelAcqTimeCam[i].Text = _VisionSystem[i].CamGrapTime.ToString();
                        ListLabelVisionTimeCam[i].Text = _VisionSystem[i].TimeVision;
                    }
                }
            }
        }
        private void CallModelAutoPLC()
        {
            if (formOption.Parameters.Option.CallModelManual) return;
            ModelColumns Col = new ModelColumns();

            int ModelNo = PLC.Read.WordUshorts[PlcDic.ModelNo];
            if (ModelNo != ModelNoInternal)
            {
                if (ModelNo >= formModel.modelTable.Table.Rows.Count - 1) return;
                if (formModel.modelTable.Table.Rows[ModelNo].Cells[Col.File].Value == null) return;
                MachineMode = ModeMachine.Manual;

                formModel.LoadAModel(ModelNo);
                MachineMode = ModeMachine.Auto;
                formMain.UpdateControlStatus();
            }
        }
        private void InitialOneTimeTimer()
        {
            if (CountStartThread <= 30)
            {
                CountStartThread++;
            }
            if (CountStartThread == 10)
            {
                threadCam1.Start();
                ConnectPLC(0);
                trd.Start();
                panelPLC1.Visible = true;
                panelPLC2.Visible = false;
                panelScanner.Visible = false;
                if (formOption != null)
                    if (formOption.Parameters != null)
                    {
                        for (int i = 0; i < NumberOfCamera; i++)
                        {
                            if (formOption.Parameters.Cam[i] != null)
                                if (formOption.Parameters.Cam[i].Use)
                                {
                                    PanelCamStatus[i].Visible = true;
                                    for (int y = 0 ; y < formModel.ListFrmVisionFileSetup[i].GetRowCount(); y++)
                                    {
                                        if (formMain.CameraVisionDisplays[i] != null)
                                            if (formMain.CameraVisionDisplays[i].List[y] != null)
                                                formMain.CameraVisionDisplays[i].List[y].RefreshDisplay();
                                    }
                                }
                        }
                    }
            }
        }
        /// <summary>
        /// Initial VISION COGNEX
        /// </summary>
        public void InitializeVision()
        {
            _VisionSystem = new VisionSystem[NumberOfCamera];
            for (int i = 0; i < _VisionSystem.Length; i++)
            {
                _VisionSystem[i] = new VisionSystem();
            }
            IsCamRunContinous = new bool[NumberOfCamera];
                IsLiveCam = new bool[NumberOfCamera];
        }
        public void InitialAllCameras()
        {
            RunWithVisionRuntimeLock(InitialAllCamerasCore);
        }
        private void InitialAllCamerasCore()
        {
            if (_shutdownRequested) return;
            formMain.SwitchModeAuto(ModeMachine.Manual);
            if (formOption?.Parameters?.Cam == null || formModel?.modelParameter?.Cam == null) return;
            if (formModel.modelParameter.Cam.Length != NumberOfCamera) return;

            for (int i = 0; i < NumberOfCamera; i++)
            {
                if (i >= formOption.Parameters.Cam.Length || formOption.Parameters.Cam[i] == null) continue;
                if (_VisionSystem[i] == null || formModel.modelParameter.Cam[i] == null) continue;

                if (!formOption.Parameters.Cam[i].Use)
                {
                    DisposeVisionMasterProcesses(i);
                    continue;
                }

                // Model Call changes PRC/exposure data, not the physical camera configuration.
                // Reuse an already-open camera and reconnect only when it is missing/closed.
                if (!IsTestNoCam[i] && (_VisionSystem[i].CAM == null || !_VisionSystem[i].CAM.IsOpen)) InitializeCamera(i);

                InitialVisionMasterProcesses(i);

                if (_VisionSystem[i].CAM != null && _VisionSystem[i].CAM.IsOpen && formModel.ListFrmVisionFileSetup[i].GetRowCount() > 0)
                    ChangeParameterCam(i, 0);
            }
        }
        private void DisposeVisionMasterProcesses(int cam)
        {
            if (_VisionSystem == null || cam < 0 || cam >= _VisionSystem.Length || _VisionSystem[cam] == null) return;
            VisionMasterProcess[] processes = _VisionSystem[cam].VisionProcesses;
            if (processes != null)
            {
                foreach (VisionMasterProcess process in processes)
                {
                    try { process?.Dispose(); } catch { }
                }
            }
            _VisionSystem[cam].VisionProcesses = new VisionMasterProcess[0];
            _VisionSystem[cam].IsVisionProcessInitial = false;
        }
        public void InitialVisionMasterProcesses(int cam)
        {
            if (_VisionSystem == null || cam < 0 || cam >= _VisionSystem.Length || _VisionSystem[cam] == null) return;
            _VisionSystem[cam].IsVisionProcessInitial = false;

            int numberOfPart = formModel.ListFrmVisionFileSetup[cam]?.GetRowCount() ?? 0;
            if (numberOfPart <= 0)
            {
                DisposeVisionMasterProcesses(cam);
                return;
            }

            // Calling the same model again must not dispose/reload identical PRC instances.
            // Apart from being unnecessary, repeated VmProcedure.Dispose() is exactly where VM 4.3
            // can hit its lazy-RelateIO assertion. Reuse the runtime when every PRC path is unchanged.
            if (CanReuseVisionMasterProcesses(cam, numberOfPart))
            {
                _VisionSystem[cam].IsVisionProcessInitial = true;
                BindVisionMasterDisplays(cam);
                WriteLogPC(LogType.Vision, $"VisionMaster Cam{cam + 1}", $"Reused {numberOfPart} runtime procedure(s).");
                return;
            }

            // A different PRC set must release the old procedures before loading the new set;
            // VmProcedure.Load registers procedures globally and duplicate Flow entries are unsafe.
            DisposeVisionMasterProcesses(cam);

            VisionMasterProcess[] loaded = new VisionMasterProcess[numberOfPart];
            try
            {
                for (int i = 0; i < numberOfPart; i++)
                {
                    loaded[i] = formModel.LoadVisionMasterProcessIndex(cam, i);
                    if (loaded[i] == null || loaded[i].Procedure == null)
                        throw new Exception($"VisionMaster PRC could not be loaded. Cam {cam + 1}, index {i}, file: {formModel.ListFrmVisionFileSetup[cam].GetFileName(i)}");
                }

                _VisionSystem[cam].VisionProcesses = loaded;
                _VisionSystem[cam].IsVisionProcessInitial = true;
                // Do NOT enable callbacks globally for every module. Runtime displays are bound to
                // specific procedures below; enabling every module callback adds unnecessary work
                // on each trigger when a PRC contains many tools.
                BindVisionMasterDisplays(cam);
                WriteLogPC(LogType.Vision, $"VisionMaster Cam{cam + 1}", $"Loaded {numberOfPart} runtime procedure(s).");
            }
            catch (Exception ex)
            {
                foreach (VisionMasterProcess process in loaded)
                {
                    try { process?.Dispose(); } catch { }
                }
                _VisionSystem[cam].VisionProcesses = new VisionMasterProcess[0];
                _VisionSystem[cam].IsVisionProcessInitial = false;
                WriteLogPC(LogType.Vision, $"VisionMaster Cam{cam + 1} Load", ex.ToString());
            }
        }
        public void BindAllVisionMasterDisplays()
        {
            if (_shutdownRequested || formMain == null || !formMain.IsUiInitialized) return;
            for (int cam = 0; cam < NumberOfCamera; cam++) BindVisionMasterDisplays(cam);
        }
        private void BindVisionMasterDisplays(int cam)
        {
            if (_shutdownRequested || formMain == null || !formMain.IsUiInitialized) return;
            if (_VisionSystem == null || cam < 0 || cam >= _VisionSystem.Length || _VisionSystem[cam] == null) return;
            if (formMain.CameraVisionDisplays == null || cam >= formMain.CameraVisionDisplays.Length || formMain.CameraVisionDisplays[cam] == null) return;

            VisionMasterProcess[] processes = _VisionSystem[cam].VisionProcesses;
            if (processes == null) return;
            int count = Math.Min(processes.Length, formMain.CameraVisionDisplays[cam].List.Count);

            for (int index = 0; index < count; index++)
            {
                VisionMasterProcess process = processes[index];
                CameraVisionDisplay cameraDisplay = formMain.CameraVisionDisplays[cam].List[index];
                if (process?.Procedure == null || cameraDisplay?.partOfCams == null || cameraDisplay.partOfCams.Length == 0 || cameraDisplay.partOfCams[0]?.mDisplay == null) continue;

                // Same pattern as VisionMaster SDK samples: bind VmRenderControl once.
                // Subsequent Procedure.Run() calls update the same render source automatically.
                process.EnableDisplayCallbacks();
                VisionMasterUiHelper.BindProcedure(cameraDisplay.partOfCams[0].mDisplay, process.Procedure);
            }
        }
        private bool CanReuseVisionMasterProcesses(int cam, int numberOfPart)
        {
            VisionMasterProcess[] processes = _VisionSystem[cam].VisionProcesses;
            if (processes == null || processes.Length != numberOfPart) return false;

            for (int i = 0; i < numberOfPart; i++)
            {
                VisionMasterProcess process = processes[i];
                string requestedFile = formModel.ListFrmVisionFileSetup[cam].GetFileName(i);
                if (process == null || process.Procedure == null || !SameVisionFilePath(process.FilePath, requestedFile)) return false;
            }
            return true;
        }
        private static bool SameVisionFilePath(string path1, string path2)
        {
            try
            {
                path1 = NormalizeVisionPathForCompare(path1);
                path2 = NormalizeVisionPathForCompare(path2);
                if (string.IsNullOrWhiteSpace(path1) || string.IsNullOrWhiteSpace(path2)) return false;
                return string.Equals(Path.GetFullPath(path1).TrimEnd(Path.DirectorySeparatorChar), Path.GetFullPath(path2).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
            }
            catch { return string.Equals(path1?.Trim(), path2?.Trim(), StringComparison.OrdinalIgnoreCase); }
        }
        private static string NormalizeVisionPathForCompare(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            path = path.Trim();
            if (string.Equals(Path.GetExtension(path), ".vpp", StringComparison.OrdinalIgnoreCase))
            {
                string prc = Path.ChangeExtension(path, ".prc");
                if (File.Exists(prc)) path = prc;
            }
            return path;
        }
        public void ChangeParameterCam(int cam, int index)
        {
            try
            {
                if (_VisionSystem[cam].CAM == null) return;
                if (!_VisionSystem[cam].CAM.IsOpen) return;

                if (formOption.Parameters.Cam[cam].ImageSource == ImageSource.Cam)
                {
                    _VisionSystem[cam].CAM.ExposureTime = formModel.ListFrmVisionFileSetup[cam].GetExposure(index);
                }
            }
            catch (Exception ex)
            {
                //Log
                WriteLogPC(LogType.Vision, $"ChangeParameterCam({cam}), index {index}", ex.ToString());
            }
        }

        /// <summary>
        /// Camera
        /// </summary>
        public void InitializeCamera(int index)
        {
            if (IsTestNoCam[index]) return;
            try
            {
                _VisionSystem[index].StopWatchVision = new Stopwatch();

                if (_VisionSystem[index].CAM != null)
                {
                    _VisionSystem[index].CAM.ImageReceived -= Camera_ImageReceived;
                    _VisionSystem[index].CAM.Error -= Camera_Error;

                    _VisionSystem[index].CAM.Dispose();
                    _VisionSystem[index].CAM = null;
                }

                switch (formOption.Parameters.Cam[index].CameraManufacture)
                {
                    // Legacy VisionPro value is mapped to HIK so old parameter files can be reused
                    // after migrating the vision runtime to VisionMaster.
                    case CameraManufacture.VisionPro:
                    case CameraManufacture.HIK:
                        {
                            _VisionSystem[index].CAM = new CamVisionClass.HIKCamera();
                            break;
                        }
                    case CameraManufacture.Basler:
                        {
                            _VisionSystem[index].CAM = new CamVisionClass.BaslerCamera();
                            break;
                        }
                    default: break;
                }
                _VisionSystem[index].CAM.No = index;

                _VisionSystem[index].CAM.ImageReceived += Camera_ImageReceived;
                _VisionSystem[index].CAM.Error += Camera_Error;
                

                switch (formOption.Parameters.Cam[index].CamConnectType)
                {
                    case CamConnectType.Gige:
                        {
                            _VisionSystem[index].CAM.Open(formOption.Parameters.Cam[index].HostIP);
                            break;
                        }
                    case CamConnectType.Usb:
                        {
                            _VisionSystem[index].CAM.OpenByDeviceID(formOption.Parameters.Cam[index].HostIP);
                            break;
                        }
                   
                    default: break;
                }
                _VisionSystem[index].CAM.ExposureTime = formModel.ListFrmVisionFileSetup[index].GetExposure(0) ;

                // _VisionSystem[index].CAM.Gain = (float)formModel.modelParameter.Cam[index].Gain;
                //_VisionSystem[index].CAM.SetReverseX(formOption.Parameters.Cam[index].ReverseX);
                //_VisionSystem[index].CAM.SetReverseY(formOption.Parameters.Cam[index].ReverseY);

                switch (formOption.Parameters.Cam[index].TriggerMode)
                {
                    case TriggerMode.Software:
                        {
                            _VisionSystem[index].CAM.SetSoftwareTriggerMode();
                            
                            break;
                        }
                    case TriggerMode.HardwareAuto:
                        {
                            _VisionSystem[index].CAM.SetLineTriggerMode();
                            _VisionSystem[index].CAM.SetLightStrobeMode(true);
                            break;
                        }
                    case TriggerMode.HardwareManual:
                        {
                            _VisionSystem[index].CAM.SetLineTriggerMode();
                            _VisionSystem[index].CAM.SetLightStrobeMode(false);
                            break;
                        }
                    default: break;
                }
                _VisionSystem[index].CAM.StartGrabbing();
            }
            catch (Exception ex)
            {
                //Log
                WriteLogPC(LogType.Vision, $"Cam Connect", $"Index:{index}, {ex.Message}");
            }
        }
        private void TriggerOneWithLight1(int index)
        {
            if (_VisionSystem[index].TriggerOne)
            {
                PLC.Write.AutoBits[PlcDic.LightOn[index]] = true;
                if (!PLC.Read.AutoBits[PlcDic.LightOn[index]])
                {
                    AcqStart(index);
                    _VisionSystem[index].TriggerOne = false;
                }
            }

        }
        private bool AcqCanStart(int index)
        {
            // Check trigger model to see if it's okay to call acq fifo's StartAcquire method
            if (_VisionSystem[index].CAM == null)
                return false;
            if (!_VisionSystem[index].CAM.IsOpen)
                return false;

            return true;
        }
        public void AcqStart(int index)
        {
            //if (_VisionSystem[index].IsTriggerStart) return;
            try
            {
                if (AcqCanStart(index))
                {
                    _VisionSystem[index].StopWatchVision.Reset();
                    _VisionSystem[index].StopWatchVision.Start();
                    _VisionSystem[index].IsTriggerStart = true;
                    _VisionSystem[index].CAM.SoftwareTrigger();
                }

            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Vision, $"Cam{index}", $"{ex.Message}");

            }
          
        }
        public void LiveCamera(int cam)
        {
            if (MachineMode == ModeMachine.Auto) return;
            if (IsCamRunContinous[cam]) return;
            if (_VisionSystem[cam] == null) return;
            if (_VisionSystem[cam].CAM == null) return;

            _VisionSystem[cam].CAM.StopGrabbing();
            _VisionSystem[cam].CAM.SetContinuousMode();
            _VisionSystem[cam].CAM.StartGrabbing();
        }
        public void StopLiveCamera(int cam)
        {
            if (MachineMode == ModeMachine.Auto) return;
            if (IsCamRunContinous[cam]) return;
            if (_VisionSystem[cam] == null) return;
            if (_VisionSystem[cam].CAM == null) return;

            _VisionSystem[cam].CAM.StopGrabbing();
            _VisionSystem[cam].CAM.SetSoftwareTriggerMode();
            _VisionSystem[cam].CAM.StartGrabbing();
        }
        private void RunContinueCam()
        {
            if (MachineMode == ModeMachine.Auto) return;

            for (int i = 0; i < NumberOfCamera; i++)
            {
                if (IsLiveCam[i]) return;
                if (_VisionSystem[i] == null) return;
                if (_VisionSystem[i].VisionProcesses == null) return;
                if (_VisionSystem[i].VisionProcesses.Length == 0 || _VisionSystem[i].VisionProcesses[0] == null) return;

                if (IsCamRunContinous[i])
                {

                    if (formOption.Parameters.Cam[i].ImageSource == ImageSource.Cam)
                    {
                        if (_VisionSystem[i].CAM == null) return;
                        if (!PLC.Read.AutoBits[PlcDic.LightOn[i]])
                            _VisionSystem[i].TriggerOne = true;
                        //AcqStart(i);
                    }
                    else
                    {
                        TriggerCamManual(i,0, false, false);
                    }
                }
            }

        }
        private void Camera_Error(object sender, CameraErrorEventArgs e)
        {
            ICamera camera = sender as ICamera;

            WriteLogPC(LogType.Vision, $"Cam{camera.No}", $"{e.Message}, 0x{e.Message}");
        }
        private readonly object _laserSetupCaptureSync = new object();
        private Action<Bitmap, int, int> _pendingLaserSetupCapture;
        private int _pendingLaserSetupCaptureCamera = -1;

        /// <summary>Request one camera frame for Laser Setup and pair it with the servo position at frame arrival.</summary>
        public bool RequestLaserSetupCapture(int cameraIndex, Action<Bitmap, int, int> onCaptured)
        {
            if (onCaptured == null || _VisionSystem == null || cameraIndex < 0 || cameraIndex >= _VisionSystem.Length
                || _VisionSystem[cameraIndex] == null || _VisionSystem[cameraIndex].CAM == null
                || !_VisionSystem[cameraIndex].CAM.IsOpen)
                return false;

            lock (_laserSetupCaptureSync)
            {
                if (_pendingLaserSetupCapture != null) return false;
                _pendingLaserSetupCapture = onCaptured;
                _pendingLaserSetupCaptureCamera = cameraIndex;
                _pendingLaserSetupCaptureAt = DateTime.Now;
            }

            // Continuous mode: use the next incoming frame. Software-trigger mode: request one frame.
            if (_VisionSystem[cameraIndex].CAM.AcquisitionMode != CameraAcquisitionMode.Continuous)
                AcqStart(cameraIndex);
            return true;
        }

        private void Camera_ImageReceived(object sender, CameraImageEventArgs e)
        {
            // Serialize camera callbacks with shutdown. A callback already in progress completes
            // before DestroyCamera disposes the SDK camera; queued callbacks are ignored.
            lock (_cameraCallbackSync)
            {
                if (_shutdownRequested)
                {
                    try { e?.Image?.Dispose(); } catch { }
                    return;
                }

                Camera_ImageReceivedCore(sender, e);
            }
        }

        private void Camera_ImageReceivedCore(object sender, CameraImageEventArgs e)
        {
            ICamera camera = sender as ICamera;
            if (camera == null) return;

            int index = camera.No;
            Action<Bitmap, int, int> scanCallback = null;
            lock (_laserSetupCaptureSync)
            {
                if (_pendingLaserSetupCapture != null && _pendingLaserSetupCaptureCamera == index)
                {
                    scanCallback = _pendingLaserSetupCapture;
                    _pendingLaserSetupCapture = null;
                    _pendingLaserSetupCaptureCamera = -1;
                    _pendingLaserSetupCaptureAt = DateTime.MinValue;
                }
            }

            if (scanCallback != null)
            {
                Bitmap scanImage = null;
                try
                {
                    // Read PLC positions only for the requested setup image, not for every camera frame.
                    int servoX = PLC.Read.WordIntegers[PlcDic.CurentPosX];
                    int servoY = PLC.Read.WordIntegers[PlcDic.CurentPosY];
                    scanImage = (Bitmap)e.Image.Clone();
                    scanCallback(scanImage, servoX, servoY);
                    scanImage = null; // ownership passed to callback
                }
                catch (Exception ex)
                {
                    WriteLogPC(LogType.Vision, "Laser Setup Scan", ex.Message);
                    // The pending request has already been consumed. Notify the caller so
                    // Auto Scan cannot remain in its waiting state after a frame-processing error.
                    try { scanCallback(null, 0, 0); } catch { }
                }
                finally
                {
                    if (scanImage != null) scanImage.Dispose();
                }
            }

            Bitmap image = (Bitmap)e.Image.Clone();
            e.Image.Dispose();
            _VisionSystem[index].CamGrapTime = (int)_VisionSystem[index].CAM.GrabTimeMs;
            // Xử lý ảnh ở camera/background thread
            ProcessImage(index, image);
            image.Dispose();
        }
        private void ProcessImage(int Cam, Bitmap image)
        {
            try
            {
                // Do some processing while acquiring next image
                if (image != null)
                {
                    // image is already a private clone made by Camera_ImageReceived.
                    // Reuse that same Bitmap all the way to VisionMaster instead of cloning it again.
                    ImageInfo ImageGrap = new ImageInfo();
                    ImageGrap.Image = image;
                    ImageGrap.Coordinate = new Coordinate();

                    
                    if (_VisionSystem[Cam].CAM.AcquisitionMode != CameraAcquisitionMode.Continuous 
                        && !formModel.IsliveCamModel)
                    {
                        switch (MachineMode)
                        {
                            case ModeMachine.Auto:
                                {
                                    _VisionSystem[Cam].ResultTriggerOne = TriggerCamAuto(Cam,_VisionSystem[Cam].TriggerIndex, ImageGrap, true, true);
                                    _VisionSystem[Cam].FinishTrigger = true;
                                   
                                    break;
                                }
                            case ModeMachine.Manual:
                                {
                                    // Do not auto-fit the render view on every manual trigger.
                                    // Re-fitting each frame is visually perceived as a jump/flicker.
                                    TriggerCamAuto(Cam, _VisionSystem[Cam].TriggerIndex, ImageGrap, false, false);
                                    break;
                                }
                            case ModeMachine.Teaching:
                                {
                                    formModel.RunOneVisionMasterProcessEdit(ImageGrap.Image);
                                    break;
                                }
                            default: break;
                        }
                        PLC.Write.AutoBits[PlcDic.LightOn[Cam]] = false;
                    }
                    else
                    {
                        // ShowBitmap clones the frame before marshaling to the UI, so the camera
                        // callback can safely dispose its source Bitmap after ProcessImage returns.
                        VisionMasterUiHelper.ShowBitmap(formMain.CameraVisionDisplays[Cam].List[0].partOfCams[0].mDisplay, ImageGrap.Image);
                    }
                }
            }
            catch (Exception ex) 
            {
                //Log
                _VisionSystem[Cam].ErrorGrap = true;
                //_VisionSystem[0].FinishTrigger = true;
                PLC.Write.AutoBits[PlcDic.LightOn[Cam]] = false;
                WriteLogPC(LogType.Vision, $"Cam{Cam}", $"{ex.Message}");
            }
            _VisionSystem[Cam].StopWatchVision.Stop();
            //_VisionSystem[Cam].TimeVision = _VisionSystem[Cam].StopWatchVision.ElapsedMilliseconds.ToString();
            _VisionSystem[Cam].IsTriggerStart = false;
        }
        private void DestroyCamera()
        {
            if (_VisionSystem == null) return;

            // Detach first so the SDK cannot enqueue more managed callbacks during disposal.
            for (int i = 0; i < NumberOfCamera && i < _VisionSystem.Length; i++)
            {
                ICamera camera = _VisionSystem[i]?.CAM;
                if (camera == null) continue;
                try { camera.ImageReceived -= Camera_ImageReceived; } catch { }
                try { camera.Error -= Camera_Error; } catch { }
            }

            // Lock order matches Camera_ImageReceived (callback lock -> Vision runtime lock).
            // This waits for an in-flight callback and any active VisionMaster run to finish.
            lock (_cameraCallbackSync)
            {
                lock (_visionRuntimeSync)
                {
                    for (int i = 0; i < NumberOfCamera && i < _VisionSystem.Length; i++)
                    {
                        if (_VisionSystem[i] == null) continue;

                        try { _VisionSystem[i].CAM?.Dispose(); }
                        catch (Exception ex) { WriteLogPC(LogType.Vision, "Dispose Camera", ex.ToString()); }
                        _VisionSystem[i].CAM = null;

                        if (_VisionSystem[i].VisionProcesses != null)
                        {
                            for (int j = 0; j < _VisionSystem[i].VisionProcesses.Length; j++)
                            {
                                try { _VisionSystem[i].VisionProcesses[j]?.Dispose(); }
                                catch (Exception ex) { WriteLogPC(LogType.Vision, "Dispose VisionMaster", ex.ToString()); }
                                _VisionSystem[i].VisionProcesses[j] = null;
                            }
                            _VisionSystem[i].VisionProcesses = null;
                        }

                        try { _VisionSystem[i].LastInputImage?.Dispose(); } catch { }
                        _VisionSystem[i].LastInputImage = null;
                    }
                }
            }
        }
        /// <summary>
        /// ThreadCam_Task1
        /// </summary>
        private void ThreadCam_Task1()
        {
            while (!_shutdownRequested)
            {
                ProcessCam(0);
                if (_shutdownRequested) break;

                //ProcessCam(1);
                //ProcessCam(2);

                TriggerOneWithLight1(0);
                //TriggerOneWithLight1(1);
                //TriggerOneWithLight1(2);
                //TriggerOneWithLight1(3);

                // Do not spin at 100% CPU while the machine is in Manual/Test mode.
                // 1 ms still gives virtually immediate software-trigger response but leaves time
                // for WinForms and VmRenderControl to repaint smoothly.
                if (MachineMode == ModeMachine.Manual) Thread.Sleep(1);
                else Thread.Yield();
            }
        }
        int[] CountDelayErrorVision = new int[3];
        private void ProcessCam(int index)
        {
            // Auto Fiducial owns the camera while its one-shot image is being acquired.
            if (index == 0 && _autoFiducialOwnsCamera) return;

            if (MachineMode == ModeMachine.Manual)
            {
                ProcessIndex[index] = 0;
                _VisionSystem[0].FinishTrigger = false;
                PLC.Write.AutoBits[PlcDic.FinishTrigger[index]] = false;
                return;
            }

            switch (ProcessIndex[index])
            {
                case 0:
                    {
                        
                        if (PLC.Read.AutoBits[PlcDic.TriggerCam[index]] )
                        {
                            PLC.Write.AutoBits[PlcDic.ResultCam[index]] = false;
                            _VisionSystem[index].FinishTrigger = false;
                            ProcessIndex[index] = 5;
                        }
                        break;
                    }
                case 5:
                    {
                        //TriggerCam
                        CountDelayErrorVision[index] = 0;
                        _VisionSystem[index].TriggerOne = true;
                        ProcessIndex[index] = 10;
                        break;
                    }
                case 10:
                    {
                        //_VisionSystem[index].FinishTrigger
                        if (_VisionSystem[index].FinishTrigger)
                        {
                            PLC.Write.AutoBits[PlcDic.FinishTrigger[index]] = true;
                            _VisionSystem[index].TriggerOne = false;
                            ProcessIndex[index] = 15;
                        }
                        //else
                        //{
                        //    if (CountDelayErrorVision[index]++ > 9999999)
                        //    {
                        //        CountDelayErrorVision[index] = 0;
                        //        ProcessIndex[index] = 11;
                        //    }
                        //}
                        

                        break;
                    }
                case 11:
                    {
                        if (CountDelayErrorVision[index]++ > 999999)
                        {
                            ProcessIndex[index] = 0;
                        }
                        break;
                    }
                case 15:
                    {
                        //Done
                        {
                            if (!PLC.Read.AutoBits[PlcDic.TriggerCam[index]])
                            {
                                _VisionSystem[index].FinishTrigger = false;
                                PLC.Write.AutoBits[PlcDic.FinishTrigger[index]] = false;
                                ProcessIndex[index] = 0;
                            }
                        }
                        break;
                    }

                default: break;
            }
        }
        public int TriggerCamAuto(int cam,int index, ImageInfo cogImage8Grey, bool IsFitImage, bool IsFilmStrip)
        {
            Stopwatch stopWatch = Stopwatch.StartNew();
            int result = 0;
            if (IsTestNoCam[cam]) return 0;
            //if (!IsCamConnected) return 0;
            if (!_VisionSystem[cam].IsVisionProcessInitial) return 0;
            try
            {
                switch (cam)
                {
                    case 0:
                        {
                            result = VisionRun(cam, index, cogImage8Grey, IsFitImage, IsFilmStrip);
                            break;
                        }
                    case 1:
                        {
                            result = VisionRun(cam, index, cogImage8Grey, IsFitImage, IsFilmStrip);
                            break;
                        }
                    case 2:
                        {
                            result = VisionRun(cam, index, cogImage8Grey, IsFitImage, IsFilmStrip);
                            break;
                        }
                    case 3:
                        {
                            result = VisionRun(cam, index, cogImage8Grey, IsFitImage, IsFilmStrip);
                            break;
                        }
                    default: break;
                }
                int indexExport = 0;
                CreatFilmStripOne(cam, indexExport, result, IsFilmStrip, cogImage8Grey?.Image);
            }
            catch (VM.PlatformSDKCS.VmException ex)
            {
                result = 0;
                //Log
                WriteLogPC(LogType.Vision, $"TriggerAutoCam{cam}, Index{index}", ex.Message);
            }
            catch (Exception ex)
            {
                //Log
                WriteLogPC(LogType.Vision, $"TriggerAutoCam{cam}, Index{index}", ex.Message);
                result = 0;
            }
            stopWatch.Stop();
            TimeSpan ts = stopWatch.Elapsed;
            _VisionSystem[cam].TimeVision = $"{ts.Seconds}.{PadLeftZeros(ts.Milliseconds, 3)}";
            return result;
        }
        public int TriggerCamManual(int cam, int index, bool IsFitImage, bool IsFilmStrip)
        {
            Stopwatch stopWatch = Stopwatch.StartNew();
            int result = 0;
            if (!_VisionSystem[cam].IsVisionProcessInitial) return 0;

            ImageInfo image = null;
            try
            {
                image = GetImageVision(cam);
                if (image == null || image.Image == null) return 0;

                result = VisionRun(cam, index, image, IsFitImage, IsFilmStrip);
                CreatFilmStripOne(cam, 0, result, IsFilmStrip, image.Image);
                _VisionSystem[cam].FinishTrigger = true;
               

            }
            catch (VM.PlatformSDKCS.VmException ex)
            {
                WriteLogPC(LogType.Vision, $"TriggerManualCam{cam}, Index{index}", ex.Message);
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Vision, $"TriggerManualCam{cam}, Index{index}", ex.Message);
            }
            finally
            {
                image?.Image?.Dispose();
            }
            stopWatch.Stop();
            TimeSpan ts = stopWatch.Elapsed;
            _VisionSystem[cam].TimeVision = $"{ts.Seconds}.{PadLeftZeros(ts.Milliseconds, 3)}";
            return result;
        }

        public ImageInfo GetImageVision(int cam)
        {
            ImageInfo thisImageRun = new ImageInfo { Coordinate = new Coordinate() };

            try
            {
                switch (formOption.Parameters.Cam[cam].ImageSource)
                {
                    case ImageSource.Cam:
                        return thisImageRun;

                    case ImageSource.Folder:
                        if (formOption.FolderImageFiles[cam] == null || formOption.FolderImageFiles[cam].Length == 0) return null;
                        if (formOption.IndexImageFolder[cam] >= formOption.FolderImageFiles[cam].Length) formOption.IndexImageFolder[cam] = 0;

                        string folderFile = formOption.FolderImageFiles[cam][formOption.IndexImageFolder[cam]];
                        thisImageRun.Image = VisionMasterUiHelper.LoadBitmapUnlocked(folderFile);
                        formOption.IndexImageFolder[cam]++;
                        return thisImageRun;

                    case ImageSource.File:
                        string fileName = formOption.FileImagePaths[cam];
                        if (string.IsNullOrWhiteSpace(fileName)) fileName = formOption.Parameters.Cam[cam].ImageFile;
                        thisImageRun.Image = VisionMasterUiHelper.LoadBitmapUnlocked(fileName);
                        return thisImageRun;
                }
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Vision, $"GetImageVision Cam{cam}", ex.ToString());
            }

            return thisImageRun.Image == null ? null : thisImageRun;
        }
        //private int VisionRun(int cam, int index, ImageInfo imageInput, bool isFitImage)
        //{
        //    return VisionRun(cam, index, imageInput, isFitImage, false);
        //}
        private int VisionRun(int cam, int index, ImageInfo imageInput, bool isFitImage, bool isFilmStrip)
        {
            lock (_visionRuntimeSync)
            {
                if (_shutdownRequested) return 0;
                return VisionRunCore(cam, index, imageInput, isFitImage, isFilmStrip);
            }
        }
        private int VisionRunCore(int cam, int index, ImageInfo imageInput, bool isFitImage, bool isFilmStrip)
        {
            int result = 0;

            if (imageInput == null || imageInput.Image == null) return 0;

            try
            {
                if (_VisionSystem[cam].VisionProcesses == null || index < 0 || index >= _VisionSystem[cam].VisionProcesses.Length)
                    throw new Exception($"VisionMaster process index invalid. Cam {cam}, index {index}.");

                VisionMasterProcess process = _VisionSystem[cam].VisionProcesses[index];
                if (process == null)
                    throw new Exception($"_VisionSystem[{cam}].VisionProcesses[{index}] == null");

                if (MachineMode != ModeMachine.Teaching)
                {
                    // Trigger hot path: ONE camera Bitmap -> SetImageData -> Procedure.Run -> result.
                    // Cache full-resolution input/output images only if FilmStrip saving really needs them.
                    bool saveOriginal = isFilmStrip && formOption?.Parameters?.Cam != null && cam < formOption.Parameters.Cam.Length && formOption.Parameters.Cam[cam] != null && (formOption.Parameters.Cam[cam].SaveOrigin || formOption.Parameters.Cam[cam].SaveOriginSeparate);
                    bool saveGraphic = isFilmStrip && formOption?.Parameters?.Cam != null && cam < formOption.Parameters.Cam.Length && formOption.Parameters.Cam[cam] != null && formOption.Parameters.Cam[cam].SaveGraphic;
                    result = process.Run(imageInput.Image, saveOriginal, saveGraphic);

                    // Consume one PLC-requested Check Code trigger in this Vision run only.
                    if (PLC.Read.AutoBits[PlcDic.Require_CheckCode] &&
                        PLC.Read.AutoBits[PlcDic.StartCheckCode] &&
                        Interlocked.CompareExchange(ref _autoCodeCapturePending, 0, 1) == 1)
                    {
                        AutoCaptureCodeResult(process, _autoCodeIndex);
                    }

                    WriteLogPC(LogType.Vision, $"Vision{cam},Index{index}", result.ToString());
                    PLC.Write.AutoBits[PlcDic.ResultCam[cam]] = result != 0;

                    //if (!string.IsNullOrWhiteSpace(process.LastError))
                    //    WriteLogPC(LogType.Vision, $"Vision{cam},Index{index}", process.LastError);
                }

                // Do not write a UI + disk log for every successful trigger.
                // In V10 this queued a WinForms ListView update and File.AppendAllText on every shot,
                // which produced the visible stop-go repaint in the video. Errors are still logged.
            }
            catch (VM.PlatformSDKCS.VmException ex)
            {
                result = 0;
                PLC.Write.AutoBits[PlcDic.ResultCam[cam]] = false;
                WriteLogPC(LogType.Vision, $"Vision{cam},Index{index}", ex.Message);
            }
            catch (Exception ex)
            {
                result = 0;
                PLC.Write.AutoBits[PlcDic.ResultCam[cam]] = false;
                WriteLogPC(LogType.Vision, $"Vision{cam},Index{index}", ex.ToString());
            }

            _VisionSystem[cam].ErrorVision = result == 0;
            return result;
        }
        /// <summary>
        /// FilmStrip
        /// </summary>
      
        public string FirstTimeTrigger = "";
        private Bitmap ImageShowFilmStip = null;
        private bool IsGettingResult = false;
        private void CreatFilmStripOne(int cam, int index, int result, bool Enable, Bitmap sourceImage = null)
        {
            // Manual trigger passes Enable=false. The old guard had been commented out, so even a
            // manual click performed directory creation, render capture/JPEG save and synchronous
            // UI Invoke calls. That was one of the main causes of the visible trigger stutter.
            if (!Enable) return;
            if (formMain.CameraVisionDisplays[cam].List[index].partOfCams[0].mDisplay == null) return;
            if (!formOption.Parameters.Cam[cam].SaveGraphic && !formOption.Parameters.Cam[cam].SaveOrigin) return;
            string LotNo = formMain.scannedValue;
            int Floor = cam == 0 ? PLC.Read.WordUshorts[PlcDic.ModelNo] : PLC.Read.WordUshorts[PlcDic.ModelNo];
            string Cassette = cam == 0 ? "A" : "B";
            string[] arrListStr = LotNo.Split(' ');
            string LotNoString = arrListStr[0];
            string FloorString = PadLeftZeros(Floor, 2);

            //if (!Enable) return;
            string Datetimenow = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
            string FileName = $"{Datetimenow}";
            string CamNoString = (cam + 1).ToString();
            string thisCamJigNoString = PadLeftZeros(CamJigNo[cam], 6);
            FileName += $"_index{index}_QR_{_VisionSystem[cam].Code}";
            string ResultString = result == 1 ? "OK" : "NG";
            string FolderName = DateTime.Now.ToString("yyyy-MM-dd");
            string subpathOrigin = formOption.Parameters.CommonPath + $"\\Cam{CamNoString}\\Origin\\{FolderName}\\{formModel.modelParameter.ModelName}\\Lot_{formMain.txtLot.Text}\\{ResultString}" ;

            string subpathOriginSeparate = formOption.Parameters.CommonPath + $"\\Cam{CamNoString}\\OriginSeparate\\{FolderName}\\{formModel.modelParameter.ModelName}\\Lot_{formMain.txtLot.Text}\\{ResultString}";

            string subpathGraphic = formOption.Parameters.CommonPath + $"\\Cam{CamNoString}\\Graphic\\{FolderName}\\{formModel.modelParameter.ModelName}\\Lot_{formMain.txtLot.Text}\\{ResultString}" ;

            bool IsExitFolderOrigin = Directory.Exists(subpathOrigin);
            if (!IsExitFolderOrigin) Directory.CreateDirectory(subpathOrigin);

            bool IsExitFolderOriginSeparate = Directory.Exists(subpathOriginSeparate);
            if (!IsExitFolderOriginSeparate) Directory.CreateDirectory(subpathOriginSeparate);

            bool IsExitFolderGraphic = Directory.Exists(subpathGraphic);
            if (!IsExitFolderGraphic) Directory.CreateDirectory(subpathGraphic);
            
            string thisPathFileOrigin = subpathOrigin + "\\" + FileName + ".jpg";

            string thisPathFileOriginSeparate = subpathOriginSeparate + "\\" + FileName + ".jpg";

            string thisPathFileGraphic = subpathGraphic + "\\" + FileName + ".jpg";

            SaveImageGraphic(thisPathFileGraphic, cam, index, sourceImage);
            IsGettingResult = true;
            CamJigNo[cam]++;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    UpdateResultTable();
                    formMain.UpdateControlStatus();
                    IsGettingResult = false;
                }));
            }
            catch
            {
                IsGettingResult = false;
            }
            Bitmap original = sourceImage;
            if (original == null && _VisionSystem[cam].VisionProcesses != null && index < _VisionSystem[cam].VisionProcesses.Length)
                original = _VisionSystem[cam].VisionProcesses[index]?.LastInputImage;

            if (formOption.Parameters.Cam[cam].SaveOrigin && original != null) original.Save(thisPathFileOrigin, ImageFormat.Jpeg);
            if (formOption.Parameters.Cam[cam].SaveOriginSeparate && original != null) original.Save(thisPathFileOriginSeparate, ImageFormat.Jpeg);

        
        }
        private void UpdateResultTable()
        {
           
        }
        private void DeleteOldFolderImage(string CommonPathDic,int cam )
        {
            try
            {
                if(cam == 1)
                {
                    string FolderDate = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd");
                    string subpathOrigin1 = CommonPathDic + "\\Cam1\\Origin\\" + FolderDate;
                    string subpathGraphic1 = CommonPathDic + "\\Cam1\\Graphic\\" + FolderDate;
                    if (Directory.Exists(subpathOrigin1)) Directory.Delete(subpathOrigin1, true);
                    if (Directory.Exists(subpathGraphic1)) Directory.Delete(subpathGraphic1, true);
                }
                else if(cam==2)
                {
                    string FolderDate = DateTime.Today.AddDays(-2).ToString("yyyy-MM-dd");
                    string subpathOrigin2 = CommonPathDic + "\\Cam2\\Origin\\" + FolderDate;
                    string subpathGraphic2 = CommonPathDic + "\\Cam2\\Graphic\\" + FolderDate;
                    if (Directory.Exists(subpathOrigin2)) Directory.Delete(subpathOrigin2, true);
                    if (Directory.Exists(subpathGraphic2)) Directory.Delete(subpathGraphic2, true);
                }
               
            }
            catch (Exception) { }

        }

        static Bitmap bmp_img_Display = null;
        private void SaveImageGraphic(string Path, int cam, int index, Bitmap sourceImage = null)
        {
            try
            {
                if (formOption.Parameters.Cam[cam].SaveGraphic)
                {
                    if (File.Exists(Path)) throw new Exception($"{Path}, Graphic Image file already Exists.");
                    Bitmap fallback = _VisionSystem[cam].VisionProcesses != null && index < _VisionSystem[cam].VisionProcesses.Length
                        ? _VisionSystem[cam].VisionProcesses[index]?.LastOutputImage
                        : null;
                    if (fallback == null) fallback = sourceImage;

                    bmp_img_Display = VisionMasterUiHelper.SaveRenderedImage(formMain.CameraVisionDisplays[cam].List[index].partOfCams[0].mDisplay, Path, fallback);
                    if (bmp_img_Display == null) throw new Exception("VisionMaster display image is null.");

                    ImageShowFilmStip?.Dispose();
                    ImageShowFilmStip = new System.Drawing.Bitmap(bmp_img_Display);
                    bmp_img_Display.Dispose();
                    bmp_img_Display = null;
                }
            }
            catch (AccessViolationException ex)
            {
                //Log
                WriteLogPC(LogType.Vision, $"SaveImageGraphic", ex.Message);
            }
            catch (Exception ex)
            {
                //Log
                WriteLogPC(LogType.Vision, $"SaveImageGraphic", ex.Message);
            }
        }
        private string PadLeftZeros(int Data, int Count)
        {
            string text = "0000000000" + Math.Abs(Data);
            if (Data < 0)
            {
                return "-" + text.Substring(text.Length - Count + 1);
            }
            string result = text.Substring(text.Length - Count);
            return result;
        }
        /// <summary>
        /// Scanner
        /// </summary>
        public void ScannerConnect()
        {
            try
            {
                if (!Matrix220.IsOpen)
                {
                    Matrix220.PortName = formOption.Parameters.Scanner.PortName;
                    Matrix220.BaudRate = formOption.Parameters.Scanner.BaudRate;
                    Matrix220.DataBits = formOption.Parameters.Scanner.DataBits;
                    Parity sParity = (Parity)Enum.Parse(typeof(Parity), formOption.Parameters.Scanner.Parity, true);
                    StopBits sStopBits = (StopBits)Enum.Parse(typeof(StopBits), formOption.Parameters.Scanner.StopBits, true);
                    Matrix220.Parity = sParity;
                    Matrix220.StopBits = sStopBits;
                    Matrix220.Open();
                    lbScannerConected.BackColor = Matrix220.IsOpen ? Color.Green : Color.IndianRed;
                }
            }
            catch (Exception ex)
            {
                //LOG
                WriteLogPC(LogType.Main, "Scanner", "Connect Fail");
                System.Windows.Forms.MessageBox.Show(ex.ToString(), "Scanner", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        public void ScannerDisconnect()
        {
            if (Matrix220.IsOpen)
            {
                Matrix220.Close();
            }
            lbScannerConected.BackColor = Matrix220.IsOpen ? Color.Green : Color.IndianRed;
        }
        private void Scanner_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            string BarcodeReceived = Matrix220.ReadLine();

            if (BarcodeReceived.Contains("\r"))
            {
                BarcodeReceived = BarcodeReceived.Replace("\r", "");
            }
            if (BarcodeReceived.Contains("\n"))
            {
                BarcodeReceived = BarcodeReceived.Replace("\n", "");
            }
            _VisionSystem[0].Code = BarcodeReceived;

            Invoke(new EventHandler(DisplayBarcodeRecived));
           
                
        }
        private void DisplayBarcodeRecived(object s, EventArgs e)
        {

            //LOG
            WriteLogPC(LogType.Main, "Scanner", $"Code: {_VisionSystem[0].Code}");
        }

        ///<summary>
        /// Print - Laser marking
        ///</summary>
        public TcpListener Printerlistener;
        private TcpClient Printerclient;
        private NetworkStream Printerstream;
        private SerialPort PrinterSerialPort;
        private readonly int Printerport = 1000;
        private readonly object PrinterWriteLock = new object();
        public event Action<string> DataReceived;
        public int IndexPatternAuto = 0;
        public int RankIndex = 0;

        public void PrinterConnect()
        {
            PrinterStop(false);
            if (formOption == null || formOption.Parameters == null)
                throw new InvalidOperationException("Printer parameters are not loaded.");

            if (formOption.Parameters.Printer.ConnectionMode == PrinterConnectionMode.SerialPort)
            {
                PrinterSetting setting = formOption.Parameters.Printer;
                PrinterSerialPort = new SerialPort(setting.PortName, setting.BaudRate,
                    (Parity)Enum.Parse(typeof(Parity), setting.Parity, true),
                    setting.DataBits, (StopBits)Enum.Parse(typeof(StopBits), setting.StopBits, true));
                PrinterSerialPort.DataReceived += PrinterSerialPort_DataReceived;
                PrinterSerialPort.Open();
                WriteLogPC(LogType.Main, "Printer", "COM connected: " + setting.PortName);
                SetPrinterConnectionStatus(true);
            }
            else
            {
                Printerlistener = new TcpListener(IPAddress.Any, Printerport);
                Printerlistener.Start();
                WriteLogPC(LogType.Main, "Printer", "TCP/IP Server listening on port " + Printerport);
                Printerlistener.BeginAcceptTcpClient(PrinterOnClientConnected, null);
            }
        }

        private void SetPrinterConnectionStatus(bool connected)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
                BeginInvoke(new Action<bool>(SetPrinterConnectionStatus), connected);
            else
                lblPrinterConnection.BackColor = connected ? Color.Green : Color.Red;
        }

        public void InitialPrinter()
        {
            // Kept for compatibility with older callers. Connection is now controlled in Option.
            PrinterConnect();
        }

        public void PrinterOnClientConnected(IAsyncResult ar)
        {
            try
            {
                TcpListener listener = Printerlistener;
                if (listener == null) return;
                TcpClient client = listener.EndAcceptTcpClient(ar);
                Printerclient = client;
                Printerstream = client.GetStream();
                WriteLogPC(LogType.Main, "Printer", "TCP client connected.");
                SetPrinterConnectionStatus(true);
                Thread thread = new Thread(PrinterReceiveData) { IsBackground = true };
                thread.Start(client);
            }
            catch (ObjectDisposedException) { }
            catch (Exception ex) { WriteLogPC(LogType.Main, "Printer", "Accept error: " + ex.Message); }
        }

        private void PrinterReceiveData(object state)
        {
            TcpClient client = state as TcpClient;
            byte[] buffer = new byte[1024];
            try
            {
                NetworkStream stream = client.GetStream();
                while (client.Connected)
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead <= 0) break;
                    string receivedText = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    WriteLogPC(LogType.Main, "Printer", "Received: " + receivedText);
                    Printer_HandleDataReceived(receivedText);
                    DataReceived?.Invoke(receivedText);
                }
            }
            catch (Exception ex) { WriteLogPC(LogType.Main, "Printer", "Receive error: " + ex.Message); }
            finally
            {
                try { client.Close(); } catch { }
                if (ReferenceEquals(Printerclient, client))
                {
                    Printerclient = null;
                    Printerstream = null;
                    SetPrinterConnectionStatus(false);
                }
                WriteLogPC(LogType.Main, "Printer", "TCP client disconnected.");
                try
                {
                    if (Printerlistener != null)
                        Printerlistener.BeginAcceptTcpClient(PrinterOnClientConnected, null);
                }
                catch (Exception ex) { WriteLogPC(LogType.Main, "Printer", "Reconnect wait error: " + ex.Message); }
            }
        }

        private void PrinterSerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                SerialPort port = sender as SerialPort;
                if (port == null || !port.IsOpen) return;
                string receivedText = port.ReadExisting();
                if (string.IsNullOrWhiteSpace(receivedText)) return;
                WriteLogPC(LogType.Main, "Printer", "Received: " + receivedText);
                Printer_HandleDataReceived(receivedText);
                DataReceived?.Invoke(receivedText);
            }
            catch (Exception ex) { WriteLogPC(LogType.Main, "Printer", "COM receive error: " + ex.Message); }
        }

        private bool IsPrinterConnected
        {
            get
            {
                if (formOption != null && formOption.Parameters != null &&
                    formOption.Parameters.Printer.ConnectionMode == PrinterConnectionMode.SerialPort)
                    return PrinterSerialPort != null && PrinterSerialPort.IsOpen;
                return Printerclient != null && Printerclient.Connected;
            }
        }

        public bool PrinterSendData(string message)
        {
            if (message == null) message = string.Empty;
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(message);
                lock (PrinterWriteLock)
                {
                    if (PrinterSerialPort != null && PrinterSerialPort.IsOpen)
                        PrinterSerialPort.Write(data, 0, data.Length);
                    else if (Printerclient != null && Printerclient.Connected && Printerstream != null)
                        Printerstream.Write(data, 0, data.Length);
                    else
                    {
                        WriteLogPC(LogType.Main, "Printer", "Send failed: printer is not connected.");
                        return false;
                    }
                }
                WriteLogPC(LogType.Main, "Printer", "Sent: " + message);
                return true;
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "Printer", "Send error: " + ex.Message);
                return false;
            }
        }

        private void Printer_HandleDataReceived(string PrinterReceived)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(PrinterReceived))
                    return;

                string[] requests = PrinterReceived.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string request in requests)
                    Printer_HandleSingleRequest(request.Trim());
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "Printer_Handle", ex.Message);
            }
        }

        private void Printer_HandleSingleRequest(string PrinterReceived)
        {
            try
            {
                string[] parts = PrinterReceived.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) return;
                string requestType = parts[0].ToUpperInvariant();
                string direction = parts.Length > 1 ? parts[1] : "";
                string position = parts.Length > 2 ? parts[2].ToUpperInvariant() : "";

                string productNo, serialNo, rank, error;
                if (!AutoTryGetProductPrintData(IndexPatternAuto, _autoMarkingSurface,
                    out productNo, out serialNo, out rank, out error))
                    throw new InvalidOperationException(error);

                string printType = "";
                string markingRotate = "";
                string markingPosition = "";
                string uiDate = "";
                Action readMarking = () =>
                {
                    formModel.laserSettingLayout.SwitchSurface(_autoMarkingSurface);
                    formModel.laserSettingLayout.SaveCurrentSurfaceToMemory();
                    if (formModel.laserSettingLayout.markings == null ||
                        IndexPatternAuto < 0 || IndexPatternAuto >= formModel.laserSettingLayout.markings.Count)
                        throw new InvalidOperationException("Current Marking item was not found.");
                    var currentMarking = formModel.laserSettingLayout.markings[IndexPatternAuto];
                    printType = currentMarking.PrintType ?? "";
                    markingRotate = currentMarking.Rotate ?? "";
                    markingPosition = currentMarking.Type ?? "";
                    if (formMain != null) uiDate = formMain.txtYMMDDN.Text ?? "";
                };
                if (InvokeRequired) Invoke(readMarking); else readMarking();
                bool mesEnabled = formOption != null && formOption.Parameters != null &&
                                  formOption.Parameters.MES.MesEnabel;
                string ymmddn = mesEnabled
                    ? (MesDataInfomation?.YMMDDN ?? "")
                    : uiDate;
                if (string.IsNullOrWhiteSpace(serialNo) || string.IsNullOrWhiteSpace(ymmddn))
                    throw new InvalidOperationException("Product Serial No or YMMDDN is empty.");

                string payload = " ";
                if (requestType == "CODE")
                {
                    if (printType.Equals("CODE", StringComparison.OrdinalIgnoreCase))
                        payload = ymmddn + serialNo;
                }
                else if (requestType == printType && parts.Length >= 3 &&
                    direction == markingRotate &&
                    position.Equals(markingPosition, StringComparison.OrdinalIgnoreCase))
                {
                    if (printType.IndexOf("Text1", StringComparison.OrdinalIgnoreCase) >= 0)
                        payload = serialNo;
                    else if (printType.IndexOf("Text2", StringComparison.OrdinalIgnoreCase) >= 0)
                        payload = ymmddn + Environment.NewLine + rank;
                    else if (printType.IndexOf("Text3", StringComparison.OrdinalIgnoreCase) >= 0)
                        payload = serialNo + Environment.NewLine + ymmddn + Environment.NewLine + rank;
                }

                WriteLogPC(LogType.Main, "Printer",
                    "ProductNo=" + productNo + ", SN=" + serialNo + ", Request=" + requestType);
                PrinterSendData(payload);
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "Printer_Handle", ex.Message);
                PrinterSendData(" ");
            }
        }

        public void PrinterStop()
        {
            PrinterStop(true);
        }

        private void PrinterStop(bool writeLog)
        {
            try { if (PrinterSerialPort != null) { PrinterSerialPort.DataReceived -= PrinterSerialPort_DataReceived; if (PrinterSerialPort.IsOpen) PrinterSerialPort.Close(); PrinterSerialPort.Dispose(); } } catch { }
            PrinterSerialPort = null;
            try { Printerstream?.Close(); } catch { }
            try { Printerclient?.Close(); } catch { }
            Printerstream = null;
            Printerclient = null;
            try { Printerlistener?.Stop(); } catch { }
            Printerlistener = null;
            SetPrinterConnectionStatus(false);
            if (writeLog) WriteLogPC(LogType.Main, "Printer", "Printer disconnected.");
        }

        private void IncreaseOneSerialNo()
        {
            //LOG
            this.Invoke(new Action(() => {
                int CurrentSerialNo_int = Convert.ToInt32(formMain.txtSerialNo.Text);
                string NewSerialNo = PadLeftZeros(CurrentSerialNo_int + 1, 6);
                formMain.txtSerialNo.Text = NewSerialNo;
                formMain.txt1STbarcode.Text = formMain.txtYMMDDN.Text + formMain.txtSerialNo.Text;


                //Reset Rank Index
                if (formOption.Parameters.MES.MesEnabel)
                {
                    InitialDGVRank();
                    if (MesDataInfomation.Rank != null)
                    {
                        RankIndex++;
                        if (RankIndex >= MesDataInfomation.Rank.Length)
                        {
                            RankIndex = 0;
                        }
                    }
                    else
                    {
                        RankIndex = 0;
                    }
                }
                else
                {
                    RankIndex++;
                    if (RankIndex >= 2) RankIndex = 0;
                }


            }));

        }
        private void InitialDGVRank()
        {

            for (int i = 0; i < formMain.dgvRank.Rows.Count; i++)
            {
                formMain.dgvRank.Rows[i].DefaultCellStyle.BackColor = Color.White;
            }
            formMain.dgvRank.Rows[RankIndex].DefaultCellStyle.BackColor = Color.Green;
            formMain.lbRankIndex.Text = $"Rank {RankIndex}";
            if (formOption.Parameters.MES.MesEnabel)
            {
                formMain.txtRank.Text = formMain.dgvRank.Rows[RankIndex].Cells[0].Value.ToString();
                
               
            }

        }
        /// <summary>
        /// Mes
        /// </summary>
        public MESComunication MES = new MESComunication();
        public DataInfomationSend MesDataInfomation = new DataInfomationSend();
        public void InitialMes()
        {
            MES = new MESComunication();
            MES.TransferLog += new MESComunication.TransferLogData(MES_TransferLog);
            MES.ProtocolException += new MESComunication.ProtocolExceptionEventHandler(MES_PrEx);
        }
        private void MES_TransferLog(object sender, string Type, string Data)
        {
            //Log
            this.Invoke(new Action(() =>
            {
                WriteLogPC(LogType.Mes, Type, Data);
            }));
        }
        private void MES_PrEx(object sender, ExceptionCode exCode, string information)
        {
            //Log
            this.Invoke(new Action(() =>
            {
                WriteLogPC(LogType.Mes, exCode.ToString(), information);
            }));
        }
        /// <summary>
        /// Alarm - Log - Error List
        /// </summary>
        private readonly object _logFileLock = new object();

        private void WriteLogError(string logType, string errorCode, string errorContent)
        {
            if (formOption.Parameters == null || formOption.Parameters.CommonPath == null) return;

            try
            {
                string dayTime = DateTime.Now.ToString("MM-dd-yyyy HH:mm:ss");
                string dateFolder = DateTime.Now.ToString("MM-yyyy");
                string dateFile = DateTime.Now.ToString("MM-dd-yyyy");
                string path = Path.Combine(formOption.Parameters.CommonPath, logType + "Log", dateFolder);
                string fileName = Path.Combine(path, $"{logType}Log_{dateFile}.csv");

                Directory.CreateDirectory(path);
                errorCode = (errorCode ?? "").Replace("\r", " ").Replace("\n", " ");
                errorContent = (errorContent ?? "").Replace("\r", " ").Replace("\n", " ");

                lock (_logFileLock)
                {
                    if (!File.Exists(fileName)) File.WriteAllText(fileName, "STT,DayTime,Code,Content" + Environment.NewLine, Encoding.UTF8);
                    string line = $"0,{dayTime},{errorCode},{errorContent}{Environment.NewLine}";
                    File.AppendAllText(fileName, line, Encoding.UTF8);
                }
            }
            catch (IOException ex) { Console.WriteLine(ex); }
            catch (Exception ex) { Console.WriteLine(ex); }
        }

        public void WriteLogPC(LogType logType, string code, string content)
        {
            string dateTimeNow = DateTime.Now.ToString("HH:mm:ss");
            string fileGroup = logType == LogType.Main ? "MAIN" : logType == LogType.Mes ? "MES" : "Vision";

            // File IO is never executed on the WinForms thread. Slow SSD/network/antivirus activity
            // therefore cannot freeze VmRenderControl repaint during a trigger.
            ThreadPool.QueueUserWorkItem(_ => WriteLogError(fileGroup, code, content));

            if (formMain == null || formMain.IsDisposed || !formMain.IsHandleCreated) return;
            Action updateUi = () =>
            {
                if (formMain.IsDisposed) return;
                ListView list = logType == LogType.Main ? formMain.listViewMainLog : formMain.listViewMesLog;
                ListViewItem item = new ListViewItem(dateTimeNow);
                item.SubItems.Add(code);
                item.SubItems.Add(content);
                list.Items.Add(item);
                if (list.Items.Count > 20) list.Items.RemoveAt(0);
                if (list.Items.Count > 0) list.Items[list.Items.Count - 1].EnsureVisible();
            };

            try
            {
                if (formMain.InvokeRequired) formMain.BeginInvoke(updateUi);
                else updateUi();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }
        private string[,] ReadErrorListContent(int index)
        {
            string[,] result = new string[2, 300];
            try
            {
                string PathFileParameter = $"D:\\InitialData\\ErrorListPLC{index}.csv";
                if (!File.Exists(PathFileParameter)) return null;
                string[] lines = File.ReadAllLines(PathFileParameter, Encoding.UTF8);
                if (lines.Length == 0) return null;
                ErrorListCount[index] = lines.Length;
                result = new string[2, lines.Length];
                for (int i = 0; i < lines.Length; i++)
                {
                    result[0, i] = lines[i].Split(',')[0];
                    result[1, i] = lines[i].Split(',')[1];
                }
                IsReadErrorList[index] = true;
            }
            catch (IOException ex)
            {
                result = null;
                System.Windows.Forms.MessageBox.Show(ex.ToString(), "Read Error List", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return result;
        }
        
        private void UpdateErrorListPLC1()
        {
            if (!IsReadErrorList[0]) return;

            bool IsErrorPLCTrigger = false;
            bool IsErrorEmpty = true;
            for (int i = 0; i < 14; i++)
            {
                if (PLC.Read.ErrorWord[i] != 0)
                {
                    IsErrorEmpty = false;
                }
                if (CurrentErrorWord1[i] != PLC.Read.ErrorWord[i])
                {
                    IsErrorPLCTrigger = true;
                }
            }
            if (IsErrorPLCTrigger && !IsErrorEmpty)
            {
                for (int i = 0; i < ErrorListCount[0]; i++)
                {
                    if (PLC.Read.ErrorBits[i])
                    {
                        //LOG
                        WriteLogPC(LogType.Main, ErrorListContent1[0, i], ErrorListContent1[1, i]);
                    }
                }
                for (int i = 0; i < 14; i++)
                {
                    CurrentErrorWord1[i] = PLC.Read.ErrorWord[i];
                }
            }
        }

        /// <summary>
        /// vissionData
        /// </summary>
     
      
       
        #region AUTO LASER MARKING - SHARED CORE

        // Configure these names to match the numeric outputs in the Fiducial VisionMaster PRC.
        // Leave empty until the PRC output names are confirmed; Auto must fail closed if not configured.
        public string AutoFiducialXOutputName = "Fiducial_X";
        public string AutoFiducialYOutputName = "Fiducial_Y";

        public sealed class AutoFiducialPointData
        {
            public int Id { get; set; }
            public PointF TeachPosition { get; set; }
            public PointF ActualPosition { get; set; }
        }

        /// <summary>
        /// Reads the detected Fiducial center in camera-image pixels from the last VisionMaster run.
        /// This method does not trigger the camera or move the axes.
        /// </summary>
        public bool AutoTryGetFiducialVisionPixel(
            int cameraIndex, int processIndex, out PointF imagePixel, out string error)
        {
            imagePixel = PointF.Empty;
            error = "";

            if (string.IsNullOrWhiteSpace(AutoFiducialXOutputName) ||
                string.IsNullOrWhiteSpace(AutoFiducialYOutputName))
            {
                error = "Fiducial VisionMaster X/Y output names have not been configured.";
                return false;
            }

            if (_VisionSystem == null || cameraIndex < 0 || cameraIndex >= _VisionSystem.Length ||
                _VisionSystem[cameraIndex] == null ||
                _VisionSystem[cameraIndex].VisionProcesses == null ||
                processIndex < 0 || processIndex >= _VisionSystem[cameraIndex].VisionProcesses.Length)
            {
                error = "Fiducial VisionMaster camera/process index is invalid.";
                return false;
            }

            VisionMasterProcess process = _VisionSystem[cameraIndex].VisionProcesses[processIndex];
            if (process == null)
            {
                error = "Fiducial VisionMaster process is not loaded.";
                return false;
            }

            double x;
            double y;
            if (!process.TryGetNumericOutput(AutoFiducialXOutputName, out x))
            {
                error = "VisionMaster X output was not found or is not numeric: " + AutoFiducialXOutputName;
                return false;
            }
            if (!process.TryGetNumericOutput(AutoFiducialYOutputName, out y))
            {
                error = "VisionMaster Y output was not found or is not numeric: " + AutoFiducialYOutputName;
                return false;
            }
            if (x < 0 || y < 0 || x > float.MaxValue || y > float.MaxValue ||
                process.LastInputWidth <= 0 || process.LastInputHeight <= 0 ||
                x >= process.LastInputWidth || y >= process.LastInputHeight)
            {
                error = "VisionMaster Fiducial pixel coordinate is outside the last input image.";
                return false;
            }

            imagePixel = new PointF((float)x, (float)y);
            return true;
        }

        /// <summary>
        /// Calculates translation-only X/Y offset from multiple matched Teach/Actual Fiducials.
        /// Rotation is intentionally not calculated. maxAllowedResidual <= 0 disables the residual limit.
        /// </summary>
        public bool AutoCalculateFiducialOffsetXY(
            IList<AutoFiducialPointData> points,
            double maxAllowedResidual,
            out PointF offset,
            out double maxResidual,
            out string error)
        {
            offset = PointF.Empty;
            maxResidual = 0d;
            error = "";

            if (points == null || points.Count == 0)
            {
                error = "No Fiducial points were supplied.";
                return false;
            }
            if (maxAllowedResidual < 0 || double.IsNaN(maxAllowedResidual) ||
                double.IsInfinity(maxAllowedResidual))
            {
                error = "The maximum Fiducial residual limit is invalid.";
                return false;
            }

            double sumX = 0d;
            double sumY = 0d;
            foreach (AutoFiducialPointData point in points)
            {
                if (point == null ||
                    float.IsNaN(point.TeachPosition.X) || float.IsInfinity(point.TeachPosition.X) ||
                    float.IsNaN(point.TeachPosition.Y) || float.IsInfinity(point.TeachPosition.Y) ||
                    float.IsNaN(point.ActualPosition.X) || float.IsInfinity(point.ActualPosition.X) ||
                    float.IsNaN(point.ActualPosition.Y) || float.IsInfinity(point.ActualPosition.Y))
                {
                    error = "A Fiducial Teach/Actual coordinate is invalid.";
                    return false;
                }

                sumX += point.ActualPosition.X - point.TeachPosition.X;
                sumY += point.ActualPosition.Y - point.TeachPosition.Y;
            }

            double offsetX = sumX / points.Count;
            double offsetY = sumY / points.Count;
            if (double.IsNaN(offsetX) || double.IsInfinity(offsetX) ||
                double.IsNaN(offsetY) || double.IsInfinity(offsetY) ||
                Math.Abs(offsetX) > float.MaxValue || Math.Abs(offsetY) > float.MaxValue)
            {
                error = "Calculated Fiducial offset is invalid.";
                return false;
            }

            foreach (AutoFiducialPointData point in points)
            {
                double dx = (point.ActualPosition.X - point.TeachPosition.X) - offsetX;
                double dy = (point.ActualPosition.Y - point.TeachPosition.Y) - offsetY;
                double residual = Math.Sqrt(dx * dx + dy * dy);
                if (residual > maxResidual) maxResidual = residual;
            }

            if (maxAllowedResidual > 0d && maxResidual > maxAllowedResidual)
            {
                error = "Fiducial residual exceeds the configured limit. Max residual: " +
                    maxResidual.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                return false;
            }

            offset = new PointF((float)offsetX, (float)offsetY);
            return true;
        }

        /// <summary>
        /// Resolves the serial for one Marking List row. Product No is zero-based and
        /// must be within the Array Count returned by MES. The original serial width is preserved.
        /// </summary>
        public bool AutoTryGetSerialNumber(
            string mesStartSerial,
            string productNo,
            int arrayCount,
            out string serialNumber,
            out string error)
        {
            serialNumber = "";
            error = "";

            long startSerial;
            int productIndex;
            if (string.IsNullOrWhiteSpace(mesStartSerial) ||
                !long.TryParse(mesStartSerial.Trim(), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out startSerial))
            {
                error = "Start Serial Number is empty or invalid.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(productNo) ||
                !int.TryParse(productNo.Trim(), System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out productIndex))
            {
                error = "Marking List Product No is invalid: " + (productNo ?? "");
                return false;
            }
            // ArrayCount == 0 is the defined Offline mode: no MES array limit is available.
            // Online mode still validates ProductNo against the MES Array Count.
            if (productIndex < 0 || arrayCount < 0 || (arrayCount > 0 && productIndex >= arrayCount))
            {
                error = "Product No is outside the configured Array Count range.";
                return false;
            }

            try
            {
                long resolved = checked(startSerial + productIndex);
                serialNumber = resolved.ToString(
                    new string('0', Math.Max(1, mesStartSerial.Trim().Length)),
                    System.Globalization.CultureInfo.InvariantCulture);
                return true;
            }
            catch (OverflowException)
            {
                error = "Resolved Serial Number exceeds the supported numeric range.";
                return false;
            }
        }

        /// <summary>
        /// Resolves the serial/rank for a Marking item using its ProductNo.
        /// ProductNo is the zero-based product index supplied by the Model.
        /// This resolver is shared by Printer and Check Code so TOP/BOT use the same serial.
        /// </summary>
        private bool AutoTryGetProductPrintData(int markingIndex, LaserSettingLayout.LaserSurface surface,
            out string productNo, out string serialNo, out string rank, out string error)
        {
            productNo = "";
            serialNo = "";
            rank = "";
            error = "";

            if (formModel == null || formModel.laserSettingLayout == null)
            {
                error = "Laser Setting Model is not initialized.";
                return false;
            }

            try
            {
                string localProductNo = "";
                string uiStartSerial = "";
                string uiRank = "";
                int uiArrayCount = 0;
                Action read = () =>
                {
                    formModel.laserSettingLayout.SwitchSurface(surface);
                    formModel.laserSettingLayout.SaveCurrentSurfaceToMemory();
                    if (formModel.laserSettingLayout.markings == null ||
                        markingIndex < 0 || markingIndex >= formModel.laserSettingLayout.markings.Count)
                        throw new InvalidOperationException("Marking index is outside the active surface list.");
                    localProductNo = formModel.laserSettingLayout.markings[markingIndex].Product ?? "";
                    if (formMain != null)
                    {
                        uiStartSerial = formMain.txtSerialNo.Text.Trim();
                        uiRank = formMain.txtRank.Text ?? "";
                        int.TryParse(formMain.txtArrayCount.Text, out uiArrayCount);
                    }
                };
                if (InvokeRequired) Invoke(read); else read();
                productNo = localProductNo;

                bool mesEnabled = formOption != null && formOption.Parameters != null &&
                                  formOption.Parameters.MES.MesEnabel;
                string startSerial = mesEnabled && MesDataInfomation != null
                    ? (MesDataInfomation.SerialNo ?? "") : uiStartSerial;
                int arrayCount = mesEnabled && MesDataInfomation != null
                    ? MesDataInfomation.Array : 0;
                if (!mesEnabled)
                    arrayCount = 0; // Offline: ArrayCount is intentionally zero.

                if (!AutoTryGetSerialNumber(startSerial, productNo, arrayCount,
                    out serialNo, out error))
                    return false;

                int productIndex;
                if (mesEnabled && int.TryParse(productNo, out productIndex) &&
                    MesDataInfomation != null && MesDataInfomation.Rank != null &&
                    productIndex >= 0 && productIndex < MesDataInfomation.Rank.Length)
                    rank = MesDataInfomation.Rank[productIndex] ?? "";

                // Offline rank fields are intentionally blank and are read from FormMain.
                if (!mesEnabled || string.IsNullOrWhiteSpace(rank))
                    rank = uiRank;
                return true;
            }
            catch (Exception ex)
            {
                error = "Could not resolve ProductNo print data: " + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Applies translation-only X/Y offset to a Teach machine coordinate.
        /// The original Marking List coordinate is not modified.
        /// </summary>
        public PointF AutoApplyFiducialOffsetXY(PointF teachPosition, PointF offset)
        {
            return new PointF(teachPosition.X + offset.X, teachPosition.Y + offset.Y);
        }

        /// <summary>Writes a Fiducial machine coordinate to the Fiducial PLC register pair only.</summary>
        public bool AutoWriteFiducialCoordinates(PointF machinePosition)
        {
            int x, y;
            if (!AutoTryConvertPlcCoordinate(machinePosition, out x, out y)) return false;
            PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosX] = x;
            PLC.Write.WordIntegers[PlcDic.CheckFiducial_PosY] = y;
            return true;
        }

        /// <summary>Writes a CODE inspection coordinate to the CODE PLC register pair only.</summary>
        public bool AutoWriteCodeCoordinates(PointF machinePosition)
        {
            int x, y;
            if (!AutoTryConvertPlcCoordinate(machinePosition, out x, out y)) return false;
            // Check Code uses the same scaled servo coordinate as Marking.
            PLC.Write.WordIntegers[PlcDic.CheckCode_PosX] = checked(x * 1000);
            PLC.Write.WordIntegers[PlcDic.CheckCode_PosY] = checked(y * 1000);
            return true;
        }

        /// <summary>Writes a Marking List coordinate to the Marking PLC register pair only.</summary>
        public bool AutoWriteMarkingCoordinates(PointF machinePosition)
        {
            int x, y;
            if (!AutoTryConvertPlcCoordinate(machinePosition, out x, out y)) return false;
            PLC.Write.WordIntegers[PlcDic.MarkingPosX] = x*1000;
            PLC.Write.WordIntegers[PlcDic.MarkingPosY] = y*1000;
            return true;
        }

        private static bool AutoTryConvertPlcCoordinate(PointF position, out int x, out int y)
        {
            x = 0;
            y = 0;
            if (float.IsNaN(position.X) || float.IsInfinity(position.X) ||
                float.IsNaN(position.Y) || float.IsInfinity(position.Y))
                return false;
            try
            {
                x = checked((int)Math.Round(position.X, 3));
                y = checked((int)Math.Round(position.Y, 3));
                return true;
            }
            catch (OverflowException) { return false; }
        }

        // Auto Fiducial handshake:
        // 0 = idle / wait PLC StartCheckFiducial rising edge
        // 10 = camera trigger requested / wait VisionMaster completion
        // 20 = wait PLC to release StartCheckFiducial
        // 30 = all Fiducials complete / wait Require_CheckFiducial release
        public int AutoFiducialVisionProcessIndex = 0;
        public double AutoFiducialTimeoutSeconds = 5.0;
        public PointF AutoFiducialOffset = PointF.Empty;
        private PointF _autoFiducialOffsetTop = PointF.Empty;
        private PointF _autoFiducialOffsetBottom = PointF.Empty;
        private LaserSettingLayout.LaserSurface _autoFiducialSurface = LaserSettingLayout.LaserSurface.Top;
        private LaserSettingLayout.LaserSurface _autoMarkingSurface = LaserSettingLayout.LaserSurface.Top;
        private LaserSettingLayout.LaserSurface _autoCodeSurface = LaserSettingLayout.LaserSurface.Top;
        private int _autoFiducialState;
        private bool _autoFiducialPreviousStart;
        private bool _autoFiducialOwnsCamera;
        private bool _autoFiducialFailed;
        private int _autoFiducialIndex;
        private int _autoFiducialCount;
        private int _autoFiducialServoX;
        private int _autoFiducialServoY;
        private int _autoFiducialTeachId;
        private int _autoFiducialPreviousVisionIndex;
        private PointF _autoFiducialTeachMachine;
        private DateTime _autoFiducialTriggerTime;
        private readonly List<AutoFiducialPointData> _autoFiducialResults =
            new List<AutoFiducialPointData>();

        /// <summary>
        /// Called immediately after ReadDataPLC1. A new Fiducial inspection starts only
        /// on the rising edge of PLC StartCheckFiducial while Require_CheckFiducial is ON.
        /// </summary>
        public void AutoCheckFiducial()
        {
            if (IsTestNoPLC || MachineMode != ModeMachine.Auto ||
                PLCDevice == null || PLCDevice[0] == null || !PLCDevice[0].IsConnected)
            {
                AutoResetFiducialProcess();
                return;
            }    
                

            bool startSignal = PLC.Read.AutoBits[PlcDic.StartCheckFiducial];
            bool startRising = startSignal && !_autoFiducialPreviousStart;
            _autoFiducialPreviousStart = startSignal;

            switch (_autoFiducialState)
            {
                case 0:
                    if (!startRising || !PLC.Read.AutoBits[PlcDic.Require_CheckFiducial])
                        return;
                    if (IndexProcessAutoScan != 0 ||
                        (AutoMarkingProcessIndex != 0 && AutoMarkingProcessIndex != 55) ||
                        (_autoCheckCodeState != 0 && _autoCheckCodeState != 60) ||
                        (_autoFiducialState != 0 && _autoFiducialState != 30)) return;
                    _autoFiducialSurface = AutoGetRequestedSurface();
                    if (!AutoSelectSurface(_autoFiducialSurface))
                    {
                        AutoFailFiducial("Could not select the requested TOP/BOTTOM surface.");
                        return;
                    }
                    AutoBeginFiducialCapture();
                    break;

                case 10:
                    if (_VisionSystem == null || _VisionSystem.Length == 0 ||
                        _VisionSystem[0] == null)
                    {
                        AutoFailFiducial("Camera 1 is not initialized.");
                        return;
                    }

                    if (_VisionSystem[0].FinishTrigger)
                        AutoCompleteFiducialCapture();
                    else if ((DateTime.Now - _autoFiducialTriggerTime).TotalSeconds >=
                             Math.Max(1.0, AutoFiducialTimeoutSeconds))
                        AutoFailFiducial("Timed out waiting for Fiducial camera/VisionMaster result.");
                    break;

                case 20:
                    if (!startSignal)
                    {
                        PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone] = false;
                        if (_autoFiducialFailed)
                        {
                            _autoFiducialIndex = 0;
                            _autoFiducialResults.Clear();
                            _autoFiducialFailed = false;
                            _autoFiducialState = 0;
                        }
                        else if (_autoFiducialIndex >= _autoFiducialCount)
                        {
                            PointF offset;
                            double maxResidual;
                            string error;
                            if (AutoCalculateFiducialOffsetXY(
                                _autoFiducialResults, 0d, out offset, out maxResidual, out error))
                            {
                                AutoFiducialOffset = offset;
                                if (_autoFiducialSurface == LaserSettingLayout.LaserSurface.Top)
                                    _autoFiducialOffsetTop = offset;
                                else
                                    _autoFiducialOffsetBottom = offset;
                                PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect] = true;
                                PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone] = true;
                                WriteLogPC(LogType.Vision, "Auto Fiducial",
                                    "All Fiducials passed. Offset X=" +
                                    offset.X.ToString("0.###") + ", Y=" +
                                    offset.Y.ToString("0.###") + ", Max residual=" +
                                    maxResidual.ToString("0.###"));
                                _autoFiducialState = 30;
                            }
                            else
                            {
                                AutoFailFiducial(error);
                            }
                        }
                        else
                        {
                            _autoFiducialState = 0;
                        }
                    }
                    break;

                case 30:
                    if (!PLC.Read.AutoBits[PlcDic.Require_CheckFiducial])
                    {
                        PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone] = false;
                        PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect] = false;
                        _autoFiducialIndex = 0;
                        _autoFiducialCount = 0;
                        _autoFiducialResults.Clear();
                        // Keep the measured offset for the following Auto Marking cycle.
                        _autoFiducialState = 0;
                    }
                    break;
            }
        }

        private void AutoBeginFiducialCapture()
        {
            if (!AutoSelectSurface(_autoFiducialSurface))
            {
                AutoFailFiducial("Could not restore the selected surface for Fiducial.");
                return;
            }
            if (_VisionSystem == null || _VisionSystem.Length == 0 ||
                _VisionSystem[0] == null || _VisionSystem[0].CAM == null ||
                !_VisionSystem[0].CAM.IsOpen)
            {
                AutoFailFiducial("Camera 1 is not connected.");
                return;
            }
            if (IsTestNoCam == null || IsTestNoCam.Length == 0 || IsTestNoCam[0])
            {
                AutoFailFiducial("Camera 1 is disabled in Test mode.");
                return;
            }
            if (_VisionSystem[0].CAM.AcquisitionMode == CameraAcquisitionMode.Continuous)
            {
                AutoFailFiducial("Fiducial inspection requires the camera to be in software-trigger mode.");
                return;
            }
            if (!_VisionSystem[0].IsVisionProcessInitial ||
                _VisionSystem[0].VisionProcesses == null ||
                AutoFiducialVisionProcessIndex < 0 ||
                AutoFiducialVisionProcessIndex >= _VisionSystem[0].VisionProcesses.Length ||
                _VisionSystem[0].VisionProcesses[AutoFiducialVisionProcessIndex] == null)
            {
                AutoFailFiducial("Fiducial VisionMaster process is not loaded. Check the configured process index.");
                return;
            }
            if (ProcessIndex == null || ProcessIndex.Length == 0 || ProcessIndex[0] != 0 ||
                PLC.Read.AutoBits[PlcDic.TriggerCam[0]])
            {
                AutoFailFiducial("Camera 1 is busy with another PLC trigger. Retry Fiducial after it is released.");
                return;
            }

            int fiducialId;
            PointF teachMachine;
            int fiducialCount;
            string layoutError;
            if (!AutoReadFiducialTeachPoint(_autoFiducialIndex,
                    out fiducialId, out teachMachine, out fiducialCount, out layoutError))
            {
                AutoFailFiducial(layoutError);
                return;
            }

            if (_autoFiducialIndex == 0)
            {
                _autoFiducialCount = fiducialCount;
                _autoFiducialResults.Clear();
                AutoFiducialOffset = PointF.Empty;
                if (_autoFiducialSurface == LaserSettingLayout.LaserSurface.Top)
                    _autoFiducialOffsetTop = PointF.Empty;
                else
                    _autoFiducialOffsetBottom = PointF.Empty;
                PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone] = false;
                PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect] = false;
            }

            _autoFiducialTeachId = fiducialId;
            _autoFiducialTeachMachine = teachMachine;
            _autoFiducialServoX = PLC.Read.WordIntegers[PlcDic.CurentPosX];
            _autoFiducialServoY = PLC.Read.WordIntegers[PlcDic.CurentPosY];
            _autoFiducialPreviousVisionIndex = _VisionSystem[0].TriggerIndex;
            _VisionSystem[0].TriggerIndex = AutoFiducialVisionProcessIndex;
            _VisionSystem[0].FinishTrigger = false;
            _VisionSystem[0].ErrorGrap = false;
            _VisionSystem[0].TriggerOne = true;
            _autoFiducialTriggerTime = DateTime.Now;
            _autoFiducialOwnsCamera = true;
            _autoFiducialFailed = false;
            PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone] = false;
            _autoFiducialState = 10;

            WriteLogPC(LogType.Vision, "Auto Fiducial",
                "Capture requested for Fiducial ID " + _autoFiducialTeachId +
                " at servo X=" + _autoFiducialServoX + ", Y=" + _autoFiducialServoY);
        }

        private bool AutoReadFiducialTeachPoint(
            int index, out int fiducialId, out PointF teachMachine,
            out int fiducialCount, out string error)
        {
            fiducialId = -1;
            teachMachine = PointF.Empty;
            fiducialCount = 0;
            error = "";

            if (formModel == null || formModel.laserSettingLayout == null)
            {
                error = "Laser Setting Model is not initialized.";
                return false;
            }

            try
            {
                int localId = -1;
                int localCount = 0;
                PointF localMachine = PointF.Empty;
                Func<bool> read = () =>
                {
                    formModel.laserSettingLayout.SwitchSurface(_autoFiducialSurface);
                    return formModel.laserSettingLayout.TryGetAutoFiducialMachinePosition(
                        index, out localId, out localMachine, out localCount);
                };

                bool valid = InvokeRequired ? (bool)Invoke(read) : read();
                fiducialId = localId;
                fiducialCount = localCount;
                teachMachine = localMachine;
                if (!valid)
                {
                    error = fiducialCount == 0
                        ? "No Fiducial points are configured on the active Model surface."
                        : "Fiducial index " + index + " has no valid saved machine coordinate.";
                }
                return valid;
            }
            catch (Exception ex)
            {
                error = "Could not read Model Fiducial coordinates: " + ex.Message;
                return false;
            }
        }

        private void AutoCompleteFiducialCapture()
        {
            _autoFiducialOwnsCamera = false;
            _VisionSystem[0].TriggerOne = false;
            _VisionSystem[0].TriggerIndex = _autoFiducialPreviousVisionIndex;

            VisionMasterProcess process =
                _VisionSystem[0].VisionProcesses[AutoFiducialVisionProcessIndex];

            if (_VisionSystem[0].ErrorGrap || _VisionSystem[0].ResultTriggerOne == 0)
            {
                AutoFailFiducial("VisionMaster inspection returned NG or camera acquisition failed.");
                return;
            }

            PointF pixel;
            string error;
            if (!AutoTryGetFiducialVisionPixel(
                0, AutoFiducialVisionProcessIndex, out pixel, out error))
            {
                AutoFailFiducial(error);
                return;
            }

            PointF actualMachine = PointF.Empty;
            PointF convertedMachine = PointF.Empty;
            Func<bool> convert = () =>
            {
                formModel.laserSettingLayout.SwitchSurface(_autoFiducialSurface);
                return formModel.laserSettingLayout.TryConvertAutoFramePixelToMachine(
                    _autoFiducialServoX, _autoFiducialServoY,
                    process.LastInputWidth, process.LastInputHeight,
                    pixel.X, pixel.Y, out convertedMachine);
            };

            bool converted;
            try
            {
                converted = InvokeRequired ? (bool)Invoke(convert) : convert();
                actualMachine = convertedMachine;
            }
            catch (Exception ex)
            {
                AutoFailFiducial("Pixel-to-machine conversion failed: " + ex.Message);
                return;
            }

            if (!converted)
            {
                AutoFailFiducial("Could not convert Fiducial pixel coordinates using the active Model mm/px scale.");
                return;
            }

            // This result belongs to Fiducial, so write only to the Fiducial PLC coordinate pair.
            if (!AutoWriteFiducialCoordinates(actualMachine))
            {
                AutoFailFiducial("Measured Fiducial machine coordinate exceeds the PLC integer range.");
                return;
            }

            _autoFiducialResults.Add(new AutoFiducialPointData
            {
                Id = _autoFiducialTeachId,
                TeachPosition = _autoFiducialTeachMachine,
                ActualPosition = actualMachine
            });

            PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone] = true;
            _autoFiducialIndex++;

            WriteLogPC(LogType.Vision, "Auto Fiducial",
                "Fiducial ID " + _autoFiducialTeachId +
                " detected at pixel X=" + pixel.X.ToString("0.00") +
                ", Y=" + pixel.Y.ToString("0.00") +
                "; machine X=" + actualMachine.X.ToString("0.###") +
                ", Y=" + actualMachine.Y.ToString("0.###"));

            _autoFiducialState = 20;
        }

        private void AutoFailFiducial(string error)
        {
            _autoFiducialOwnsCamera = false;
            _autoFiducialFailed = true;
            if (_VisionSystem != null && _VisionSystem.Length > 0 && _VisionSystem[0] != null)
            {
                _VisionSystem[0].TriggerOne = false;
                _VisionSystem[0].FinishTrigger = false;
                _VisionSystem[0].TriggerIndex = _autoFiducialPreviousVisionIndex;
            }

            PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone] = true;
            PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone] = false;
            PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect] = false;
            _autoFiducialState = 20;
            WriteLogPC(LogType.Vision, "Auto Fiducial NG",
                string.IsNullOrWhiteSpace(error) ? "Unknown Fiducial inspection error." : error);
        }



        // Auto Check Code state: 0 idle, 10 prepare coordinate, 15 wait PLC start,
        // 20 wait Vision result, 25 wait start release, 50 send MES, 55 wait MES ACK.
        private int _autoCheckCodeState;
        private int _autoCodeIndex;
        private int _autoCodeCount;
        private int _autoCodeCapturePending;
        private int _autoCodeCaptureDone;
        private bool _autoCodeCaptureOk;
        private string _autoCodeScanQr = "";
        private string _autoCodeExpectedPrint = "";
        private string _autoCodeActualScan = "";
        private string _autoCodeLastQr = "";
        // Unique QR values collected during the complete PCB Check Code pass.
        private readonly List<string> _autoCodeQrQueue = new List<string>();
        private int _autoCodeMesSendIndex;
        private Task<bool> _autoCodeMesSendTask;
        private bool _autoCodeAllOk = true;

        private void AutoCheckCodeProcess()
        {
            if (IsTestNoPLC || MachineMode != ModeMachine.Auto ||
                PLCDevice == null || PLCDevice[0] == null || !PLCDevice[0].IsConnected)
            {
                AutoResetCheckCodeProcess();
                return;
            }

            bool require = PLC.Read.AutoBits[PlcDic.Require_CheckCode];
            bool start = PLC.Read.AutoBits[PlcDic.StartCheckCode];

            if (!require)
            {
                if (_autoCheckCodeState != 0)
                {
                    _autoCheckCodeState = 0;
                    _autoCodeIndex = _autoCodeCount = 0;
                    Interlocked.Exchange(ref _autoCodeCapturePending, 0);
                    Interlocked.Exchange(ref _autoCodeCaptureDone, 0);
                    PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = false;
                    PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = false;
                    PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = false;
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
                    _autoCodeMesSendTask = null;
                }
                return;
            }

            switch (_autoCheckCodeState)
            {
                case 0:
                    if (IndexProcessAutoScan != 0 ||
                        (AutoMarkingProcessIndex != 0 && AutoMarkingProcessIndex != 55) ||
                        (_autoFiducialState != 0 && _autoFiducialState != 30)) return;
                    _autoCodeSurface = AutoGetRequestedSurface();
                    if (!AutoSelectSurface(_autoCodeSurface))
                    {
                        AutoCheckCodeFail("Could not select the requested TOP/BOTTOM surface.");
                        return;
                    }
                    if (!AutoTryGetMarkingCount(out _autoCodeCount, _autoCodeSurface) || _autoCodeCount <= 0)
                    {
                        AutoCheckCodeFail("Could not read Marking positions for Check Code.");
                        return;
                    }
                    _autoCodeIndex = 0;
                    _autoCodeLastQr = "";
                    _autoCodeQrQueue.Clear();
                    _autoCodeMesSendIndex = 0;
                    _autoCodeMesSendTask = null;
                    _autoCodeAllOk = true;
                    PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = false;
                    PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = false;
                    PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = false;
                    _autoCheckCodeState = 10;
                    break;

                case 10:
                    if (_autoCodeIndex >= _autoCodeCount)
                    {
                        _autoCheckCodeState = 50;
                        break;
                    }
                    if (!AutoSelectSurface(_autoCodeSurface))
                    {
                        AutoCheckCodeFail("Could not restore the selected surface for Check Code.");
                        return;
                    }
                    if (!AutoTryGetMarkingTeachPoint(_autoCodeIndex, _autoCodeSurface, out PointF teach, out string error))
                    {
                        AutoCheckCodeFail(error);
                        return;
                    }
                    PointF codeOffset = _autoCodeSurface == LaserSettingLayout.LaserSurface.Top
                        ? _autoFiducialOffsetTop : _autoFiducialOffsetBottom;
                    PointF corrected = AutoApplyFiducialOffsetXY(teach, codeOffset);
                    try
                    {
                        if (!AutoWriteCodeCoordinates(corrected))
                        {
                            AutoCheckCodeFail("Check Code coordinate is outside the PLC integer range.");
                            return;
                        }
                    }
                    catch (Exception ex)
                    {
                        AutoCheckCodeFail("Check Code coordinate conversion failed: " + ex.Message);
                        return;
                    }
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = true;
                    _autoCheckCodeState = 15;
                    break;

                case 15:
                    if (start)
                    {
                        _autoCodeScanQr = "";
                        _autoCodeExpectedPrint = "";
                        _autoCodeActualScan = "";
                        Interlocked.Exchange(ref _autoCodeCaptureDone, 0);
                        Interlocked.Exchange(ref _autoCodeCapturePending, 1);
                        PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
                        _autoCheckCodeState = 20;
                    }
                    break;

                case 20:
                    if (Interlocked.CompareExchange(ref _autoCodeCaptureDone, 0, 1) == 1)
                    {
                        PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = true;
                        if (!_autoCodeCaptureOk) _autoCodeAllOk = false;
                        AutoAddPrintScanRow(_autoCodeIndex, _autoCodeExpectedPrint,
                            _autoCodeActualScan, _autoCodeCaptureOk);
                        if (!string.IsNullOrWhiteSpace(_autoCodeScanQr))
                        {
                            _autoCodeLastQr = _autoCodeScanQr;
                            // Send each product QR once, even if multiple marking items refer to it.
                            if (!_autoCodeQrQueue.Contains(_autoCodeScanQr))
                                _autoCodeQrQueue.Add(_autoCodeScanQr);
                        }
                        _autoCheckCodeState = 25;
                    }
                    break;

                case 25:
                    if (!start)
                    {
                        PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = false;
                        _autoCodeIndex++;
                        _autoCheckCodeState = 10;
                    }
                    break;

                case 50:
                    if (formOption?.Parameters?.MES?.MesEnabel == true)
                    {
                        if (_autoCodeQrQueue.Count == 0)
                        {
                            AutoCheckCodeFail("No QR/DataMatrix result was collected from the PCB.");
                            return;
                        }
                        if (_autoCodeMesSendIndex >= _autoCodeQrQueue.Count)
                        {
                            PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = _autoCodeAllOk;
                            PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = true;
                            _autoCheckCodeState = 60;
                            break;
                        }
                        if (_autoCodeMesSendTask == null)
                        {
                            string qrToSend = _autoCodeQrQueue[_autoCodeMesSendIndex];
                            WriteLogPC(LogType.Mes, "MES Scan",
                                "Sending QR " + (_autoCodeMesSendIndex + 1) + "/" + _autoCodeQrQueue.Count + ": " + qrToSend);
                            _autoCodeMesSendTask = Task.Run(() => MES.SendScanDataToMES(qrToSend));
                        }
                        _autoCheckCodeState = 55;
                    }
                    else
                    {
                        PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = _autoCodeAllOk && _autoCodeQrQueue.Count > 0;
                        PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = true;
                        _autoCheckCodeState = 60;
                    }
                    break;

                case 55:
                    if (_autoCodeMesSendTask == null || !_autoCodeMesSendTask.IsCompleted) break;
                    bool mesAck = false;
                    try { mesAck = _autoCodeMesSendTask.GetAwaiter().GetResult(); }
                    catch (Exception ex) { WriteLogPC(LogType.Mes, "MES Scan", ex.Message); }
                    _autoCodeMesSendTask = null;
                    if (!mesAck)
                    {
                        AutoCheckCodeFail("MES did not acknowledge Scan Data. " + (MES.ExceptionCode ?? ""));
                        return;
                    }
                    string acknowledgedQr = _autoCodeQrQueue[_autoCodeMesSendIndex];
                    WriteLogPC(LogType.Mes, "MES",
                        "Scan Data acknowledged (" + (_autoCodeMesSendIndex + 1) + "/" +
                        _autoCodeQrQueue.Count + "). QR=" + acknowledgedQr);
                    _autoCodeMesSendIndex++;
                    if (_autoCodeMesSendIndex < _autoCodeQrQueue.Count)
                    {
                        // Return to state 50 and send the next product QR only after this ACK.
                        _autoCheckCodeState = 50;
                    }
                    else
                    {
                        PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = _autoCodeAllOk;
                        PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = true;
                        _autoCheckCodeState = 60;
                        WriteLogPC(LogType.Mes, "MES", "All PCB QR values were acknowledged.");
                    }
                    break;

                case 60:
                case 99:
                    // Hold completion/error until PLC releases Require_CheckCode.
                    break;
            }
        }

        private void AutoCaptureCodeResult(VisionMasterProcess process, int markingIndex)
        {
            bool ok = true;
            string expected = "";
            string actual = "";
            string qr = "";
            try
            {
                if (formModel?.laserSettingLayout?.markings == null ||
                    markingIndex < 0 || markingIndex >= formModel.laserSettingLayout.markings.Count)
                    throw new InvalidOperationException("Current Marking index is invalid.");

                LaserSettingLayout.MarkingItem marking = formModel.laserSettingLayout.markings[markingIndex];
                string type = (marking.PrintType ?? "").Replace(" ", "").ToUpperInvariant();
                bool needQr = type.Contains("QR") || type.Contains("CODE");
                bool needText = type.Contains("TEXT");
                if (!needQr && !needText)
                    throw new InvalidOperationException("Unsupported PrintType: " + marking.PrintType);

                if (needQr)
                {
                    if (!process.TryGetStringOutput("Scan_QR", out qr))
                        throw new InvalidOperationException("VisionMaster output Scan_QR was not found.");
                    // Resolve the same ProductNo-based SN used by the printer.
                    string productNo, productSerial, productRank, serialError;
                    if (!AutoTryGetProductPrintData(markingIndex, _autoCodeSurface,
                        out productNo, out productSerial, out productRank, out serialError))
                        throw new InvalidOperationException(serialError);
                    string expectedDate = formOption != null && formOption.Parameters != null &&
                                          formOption.Parameters.MES.MesEnabel
                        ? (MesDataInfomation?.YMMDDN ?? "")
                        : (formMain?.txtYMMDDN.Text ?? "");
                    string expectedQr = expectedDate + productSerial;
                    expected += expectedQr;
                    actual += qr ?? "";
                    ok &= AutoCompareScanText(expectedQr, qr);
                }

                if (needText)
                {
                    if (!process.TryGetStringOutput("Scan_Text", out string scanText))
                        throw new InvalidOperationException("VisionMaster output Scan_Text was not found.");
                    string expectedText = AutoGetExpectedTextForPrintType(type);
                    if (string.IsNullOrWhiteSpace(expectedText))
                        throw new InvalidOperationException("Cannot map MES text value for PrintType " + marking.PrintType);
                    if (expected.Length > 0) { expected += Environment.NewLine; actual += Environment.NewLine; }
                    expected += expectedText;
                    actual += scanText ?? "";
                    ok &= AutoCompareScanText(expectedText, scanText);
                }

                _autoCodeScanQr = qr ?? "";
                _autoCodeExpectedPrint = expected;
                _autoCodeActualScan = actual;
                _autoCodeCaptureOk = ok;
            }
            catch (Exception ex)
            {
                _autoCodeCaptureOk = false;
                _autoCodeExpectedPrint = expected;
                _autoCodeActualScan = actual;
                WriteLogPC(LogType.Vision, "Check Code NG", ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _autoCodeCaptureDone, 1);
            }
        }

        // MES protocol values: Value2=2-line text, Value3=1-line text, Value4=3-line text.
        private string AutoGetExpectedTextForPrintType(string printType)
        {
            string productNo, serial, rank, error;
            if (!AutoTryGetProductPrintData(_autoCodeIndex, _autoCodeSurface,
                out productNo, out serial, out rank, out error))
            {
                WriteLogPC(LogType.Vision, "Check Code", error);
                return "";
            }

            bool mesEnabled = formOption != null && formOption.Parameters != null &&
                              formOption.Parameters.MES.MesEnabel;
            string date = mesEnabled
                ? (MesDataInfomation?.YMMDDN ?? "")
                : (formMain?.txtYMMDDN.Text ?? "");
            if (printType.Contains("TEXT2")) return date + Environment.NewLine + rank;
            if (printType.Contains("TEXT3")) return serial + Environment.NewLine + date + Environment.NewLine + rank;
            if (printType.Contains("TEXT1")) return serial;
            return "";
        }

        private static bool AutoCompareScanText(string expected, string actual)
        {
            string Normalize(string value) =>
                (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n")
                    .Split('\n').Select(line => line.Trim()).Aggregate((left, right) => left + "\n" + right);
            return string.Equals(Normalize(expected), Normalize(actual), StringComparison.Ordinal);
        }

        private string AutoGetMarkingProductNo(int index)
        {
            if (formModel?.laserSettingLayout == null) return "";
            string productNo = "";
            Action read = () =>
            {
                formModel.laserSettingLayout.SaveCurrentSurfaceToMemory();
                if (formModel.laserSettingLayout.markings != null &&
                    index >= 0 && index < formModel.laserSettingLayout.markings.Count)
                    productNo = formModel.laserSettingLayout.markings[index].Product ?? "";
            };
            try { if (InvokeRequired) Invoke(read); else read(); }
            catch (Exception ex) { WriteLogPC(LogType.Main, "ProductNo", ex.Message); }
            return productNo;
        }

        private void AutoAddPrintScanRow(int index, string printData, string scanData, bool ok)
        {
            if (formMain?.dgvPrintScanDataTable == null) return;
            Action add = () =>
            {
                DataGridView grid = formMain.dgvPrintScanDataTable;
                if (grid.Columns.Count < 4) return;
                string productNo = AutoGetMarkingProductNo(index);
                int row = grid.Rows.Add();
                grid.Rows[row].Cells[0].Value = productNo;
                grid.Rows[row].Cells[1].Value = printData;
                grid.Rows[row].Cells[2].Value = scanData;
                grid.Rows[row].Cells[3].Value = ok ? "OK" : "NG";
                grid.Rows[row].DefaultCellStyle.BackColor = ok ? Color.Honeydew : Color.MistyRose;
            };
            try { if (formMain.InvokeRequired) formMain.Invoke(add); else add(); }
            catch (Exception ex) { WriteLogPC(LogType.Main, "Print/Scan Table", ex.Message); }
        }

        private void AutoCheckCodeFail(string message)
        {
            Interlocked.Exchange(ref _autoCodeCapturePending, 0);
            PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
            PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = false;
            PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = true; // Finish handshake with NG status.
            PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = false;
            PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = true;
            _autoCheckCodeState = 99;
            WriteLogPC(LogType.Main, "Check Code NG", message);
        }


        // Auto Marking process adapted from the reference machine sequence.
        // Separate from ProcessIndex[] which is reserved for camera acquisition states.
        public int AutoMarkingProcessIndex = 0;
        public double AutoPrinterWaitTimeoutSeconds = 30.0;
        private Task<DataInfomationSend> _autoMesRequestTask;
        private DateTime _autoPrinterWaitStarted;
        private int _autoMarkingCount;
        private bool AutoMarkingMesReady;
        private LaserSettingLayout.LaserSurface _autoMesDataSurface = LaserSettingLayout.LaserSurface.Top;
        private bool _autoMarkingErrorLogged;

        private void AutoMarkingProcess()
        {
            if (IsTestNoPLC || MachineMode != ModeMachine.Auto ||
                PLCDevice == null || PLCDevice[0] == null || !PLCDevice[0].IsConnected)
            {
                AutoResetMarkingProcess("Machine is not in Auto mode.");
                return;
            }

            bool start = PLC.Read.AutoBits[PlcDic.StartMarkingProcess];

            // PLC abort/reset. Do not leave any command latched.
            if (!start && AutoMarkingProcessIndex != 0 && AutoMarkingProcessIndex != 55)
            {
                AutoResetMarkingProcess("PLC released StartMarkingProcess.");
                return;
            }

            switch (AutoMarkingProcessIndex)
            {
                case 0:
                    if (!start) return;
                    if (IndexProcessAutoScan != 0 ||
                        (_autoFiducialState != 0 && _autoFiducialState != 30) ||
                        (_autoCheckCodeState != 0 && _autoCheckCodeState != 60)) return;
                    _autoMarkingSurface = AutoGetRequestedSurface();
                    if (!AutoSelectSurface(_autoMarkingSurface))
                    {
                        AutoFailMarkingProcess("Could not select the requested TOP/BOTTOM surface.");
                        return;
                    }
                    // Reuse the MES serial block when processing the opposite PCB face.
                    // Starting another cycle on the same face means a new PCB and requests fresh MES data.
                    if (!AutoMarkingMesReady || _autoMarkingSurface == _autoMesDataSurface)
                    {
                        AutoMarkingMesReady = false;
                        if (!AutoPrepareMesData()) return;
                        AutoMarkingMesReady = true;
                        _autoMesDataSurface = _autoMarkingSurface;
                    }
                    AutoMarkingProcessIndex = 5;
                    break;

                case 5:
                    IndexPatternAuto = 0;
                    RankIndex = 0;
                    if (!AutoTryGetMarkingCount(out _autoMarkingCount, _autoMarkingSurface))
                    {
                        AutoFailMarkingProcess("Could not read the Marking list from the active Model.");
                        return;
                    }
                    if (_autoMarkingCount <= 0)
                    {
                        AutoFailMarkingProcess("The active Model has no Marking items.");
                        return;
                    }
                    PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
                    PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
                    PLC.Write.AutoBits[PlcDic.MarkingComplete] = false;
                    AutoMarkingProcessIndex = 10;
                    WriteLogPC(LogType.Main, "Auto Marking",
                        "Cycle started. Marking count=" + _autoMarkingCount);
                    break;

                case 10:
                    // If PLC requested Fiducial correction for this cycle, do not start
                    // marking until the Fiducial handshake reports ALLDone.
                    if (PLC.Read.AutoBits[PlcDic.Require_CheckFiducial] &&
                        !PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone])
                        return;

                    if (IndexPatternAuto >= _autoMarkingCount)
                    {
                        AutoMarkingProcessIndex = 30;
                        break;
                    }

                    PointF teachPosition;
                    string coordinateError;
                    if (!AutoSelectSurface(_autoMarkingSurface))
                    {
                        AutoFailMarkingProcess("Could not restore the selected surface for Marking.");
                        return;
                    }
                    if (!AutoTryGetMarkingTeachPoint(IndexPatternAuto, _autoMarkingSurface, out teachPosition, out coordinateError))
                    {
                        AutoFailMarkingProcess(coordinateError);
                        return;
                    }

                    // Apply the translation calculated by the Fiducial process.
                    PointF markingOffset = _autoMarkingSurface == LaserSettingLayout.LaserSurface.Top
                        ? _autoFiducialOffsetTop : _autoFiducialOffsetBottom;
                    PointF correctedPosition = AutoApplyFiducialOffsetXY(teachPosition, markingOffset);
                    if (!AutoWriteMarkingCoordinates(correctedPosition))
                    {
                        AutoFailMarkingProcess("Marking coordinate is outside the supported PLC integer range.");
                        return;
                    }

                    // Printer_HandleDataReceived uses this index to select the same Marking item.
                    PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
                    PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
                    PLC.Write.AutoBits[PlcDic.MarkingComplete] = false;
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = true;
                    _autoPrinterWaitStarted = DateTime.Now;
                    _autoMarkingErrorLogged = false;
                    AutoMarkingProcessIndex = 15;

                    WriteLogPC(LogType.Main, "Auto Marking",
                        "Prepared Marking " + (IndexPatternAuto + 1) +
                        "/" + _autoMarkingCount +
                        " at X=" + correctedPosition.X.ToString("0.###") +
                        ", Y=" + correctedPosition.Y.ToString("0.###"));
                    break;

                case 15:
                    // The EzCard/Printer TCP service remains responsible for responding to
                    // CODE/TEXT requests using IndexPatternAuto. Wait for its connection
                    // before allowing the PLC to start the current marking item.
                    if (!IsTestNoPrint && !IsPrinterConnected)
                    {
                        if ((DateTime.Now - _autoPrinterWaitStarted).TotalSeconds >=
                            Math.Max(1.0, AutoPrinterWaitTimeoutSeconds))
                            AutoFailMarkingProcess("Timed out waiting for the selected EzCard/Printer connection mode.");
                        return;
                    }
                    AutoMarkingProcessIndex = 16;
                    break;

                case 16:
                    // Same handshake condition as the reference machine:
                    // PLC has accepted the data, or has released MarkingOneDone.
                    if (PLC.Read.AutoBits[PlcDic.MarkingStartConfirm] ||
                        !PLC.Read.AutoBits[PlcDic.MarkingOneDone])
                        AutoMarkingProcessIndex = 17;
                    break;

                case 17:
                    PLC.Write.AutoBits[PlcDic.MarkingStart] = true;
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
                    PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
                    AutoMarkingProcessIndex = 20;
                    break;

                case 20:
                    if (PLC.Read.AutoBits[PlcDic.MarkingOneDone])
                    {
                        PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
                        AutoMarkingProcessIndex = 21;
                    }
                    break;

                case 21:
                    if (!PLC.Read.AutoBits[PlcDic.MarkingOneDone])
                    {
                        IndexPatternAuto++;
                        PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
                        AutoMarkingProcessIndex = 25;
                    }
                    break;

                case 25:
                    AutoMarkingProcessIndex =
                        IndexPatternAuto < _autoMarkingCount ? 10 : 30;
                    break;

                case 30:
                    PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
                    PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
                    PLC.Write.AutoBits[PlcDic.MarkingComplete] = true;
                    AutoMarkingProcessIndex = 35;
                    WriteLogPC(LogType.Main, "Auto Marking", "All Marking items completed.");
                    break;

                case 35:
                    if (PLC.Read.AutoBits[PlcDic.MarkingCompleteConfirm])
                    {
                        PLC.Write.AutoBits[PlcDic.MarkingComplete] = false;
                        AutoMarkingProcessIndex = 55;
                    }
                    break;

                case 55:
                    if (!start)
                    {
                        AutoResetMarkingProcess("Marking cycle completed and PLC released StartMarkingProcess.");
                    }
                    break;

                case 99:
                    // Error latched. Wait for PLC to release StartMarkingProcess before retry.
                    break;
            }
        }

        /// <summary>
        /// MES is requested asynchronously so the PLC communication loop is not blocked
        /// by the MES TCP timeout. Existing Main.GetDataInfomationSerialno remains the
        /// offline-mode implementation and UI presentation path.
        /// </summary>
        private bool AutoPrepareMesData()
        {
            bool mesEnabled = formOption != null && formOption.Parameters != null &&
                              formOption.Parameters.MES.MesEnabel;

            if (!mesEnabled)
            {
                try
                {
                    Func<bool> getOffline = () => formMain != null && formMain.GetDataInfomationSerialno();
                    return InvokeRequired ? (bool)Invoke(getOffline) : getOffline();
                }
                catch (Exception ex)
                {
                    AutoFailMarkingProcess("Offline MES preparation failed: " + ex.Message);
                    return false;
                }
            }

            if (_autoMesRequestTask == null)
            {
                string lotNo = "";
                try
                {
                    Func<string> readLot = () => formMain == null ? CurrentLotNo : formMain.txtLotNo.Text.Trim();
                    lotNo = InvokeRequired ? (string)Invoke(readLot) : readLot();
                }
                catch (Exception ex)
                {
                    AutoFailMarkingProcess("Could not read Lot No from the Main screen: " + ex.Message);
                    return false;
                }

                if (string.IsNullOrWhiteSpace(lotNo)) lotNo = CurrentLotNo;
                if (string.IsNullOrWhiteSpace(lotNo))
                {
                    AutoFailMarkingProcess("Lot No is empty. Enter a Lot No before starting Auto.");
                    return false;
                }

                CurrentLotNo = lotNo;
                _autoMesRequestTask = Task.Run(() => MES.DataInformationRequest(lotNo));
                return false;
            }

            if (!_autoMesRequestTask.IsCompleted) return false;

            DataInfomationSend response = null;
            try
            {
                response = _autoMesRequestTask.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _autoMesRequestTask = null;
                AutoFailMarkingProcess("MES request failed: " + ex.Message);
                return false;
            }
            _autoMesRequestTask = null;

            if (response == null || !string.IsNullOrEmpty(MES.ExceptionCode))
            {
                AutoFailMarkingProcess("MES did not return valid Lot information: " +
                    (string.IsNullOrEmpty(MES.ExceptionCode) ? "Empty response." : MES.ExceptionCode));
                return false;
            }

            MesDataInfomation = response;
            RankIndex = 0;
            try
            {
                Action updateUi = () =>
                {
                    formMain.txtYMMDDN.Text = response.YMMDDN ?? "";
                    formMain.txtSerialNo.Text = response.SerialNo ?? "";
                    formMain.txt1STbarcode.Text = response.Code ?? "";
                    formMain.txtArrayCount.Text = response.Array.ToString();
                    formMain.dgvRank.Rows.Clear();
                    if (response.Rank != null)
                    {
                        foreach (string rank in response.Rank)
                            formMain.dgvRank.Rows.Add(rank);
                    }
                    if (response.Rank != null && response.Rank.Length > 0)
                        formMain.txtRank.Text = response.Rank[0] ?? "";
                    if (response.Rank != null && response.Rank.Length > 1)
                        formMain.txtRank2.Text = response.Rank[1] ?? "";
                    formMain.txtMesResult.Text = "MES Online. Get data infomation OK.";
                    formMain.txtMesResult.BackColor = Color.LawnGreen;
                };
                if (InvokeRequired) Invoke(updateUi); else updateUi();
            }
            catch (Exception ex)
            {
                AutoFailMarkingProcess("MES data was received but could not be applied to the Main screen: " + ex.Message);
                return false;
            }

            WriteLogPC(LogType.Mes, "MES", "MES data received. Barcode=" + (response.Code ?? "") + ", Serial=" + (response.SerialNo ?? ""));
            return true;
        }


        private LaserSettingLayout.LaserSurface AutoGetRequestedSurface()
        {
            return PLC.Read.AutoBits[PlcDic.CheckBottom]
                ? LaserSettingLayout.LaserSurface.Bot
                : LaserSettingLayout.LaserSurface.Top;
        }

        private bool AutoSelectSurface(LaserSettingLayout.LaserSurface surface)
        {
            if (formModel == null || formModel.laserSettingLayout == null) return false;
            try
            {
                Action select = () => formModel.laserSettingLayout.SwitchSurface(surface);
                if (InvokeRequired) Invoke(select); else select();
                return true;
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "Auto Surface", ex.Message);
                return false;
            }
        }

        private bool AutoTryGetMarkingCount(out int count, LaserSettingLayout.LaserSurface surface)
        {
            count = 0;
            if (formModel == null || formModel.laserSettingLayout == null) return false;
            try
            {
                Func<int> read = () =>
                {
                    formModel.laserSettingLayout.SwitchSurface(surface);
                    formModel.laserSettingLayout.SaveCurrentSurfaceToMemory();
                    return formModel.laserSettingLayout.markings == null
                        ? 0 : formModel.laserSettingLayout.markings.Count;
                };
                count = InvokeRequired ? (int)Invoke(read) : read();
                return true;
            }
            catch (Exception ex)
            {
                WriteLogPC(LogType.Main, "Auto Marking", ex.Message);
                return false;
            }
        }

        private bool AutoTryGetMarkingTeachPoint(int index, LaserSettingLayout.LaserSurface surface, out PointF position, out string error)
        {
            position = PointF.Empty;
            error = "";
            if (formModel == null || formModel.laserSettingLayout == null)
            {
                error = "Laser Setting Model is not initialized.";
                return false;
            }

            try
            {
                PointF local = PointF.Empty;
                Func<bool> read = () =>
                {
                    formModel.laserSettingLayout.SwitchSurface(surface);
                    return formModel.laserSettingLayout.TryGetAutoMarkingMachinePosition(index, out local);
                };
                bool valid = InvokeRequired ? (bool)Invoke(read) : read();
                position = local;
                if (!valid) error = "Could not read machine coordinates for Marking index " + index + ".";
                return valid;
            }
            catch (Exception ex)
            {
                error = "Could not read Marking coordinates: " + ex.Message;
                return false;
            }
        }

        private void AutoFailMarkingProcess(string message)
        {
            PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
            PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
            PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
            PLC.Write.AutoBits[PlcDic.MarkingComplete] = false;
            if (!_autoMarkingErrorLogged)
            {
                WriteLogPC(LogType.Main, "Auto Marking NG", message);
                _autoMarkingErrorLogged = true;
            }
            // Hold at idle until PLC drops StartMarkingProcess; no false completion is sent.
            AutoMarkingProcessIndex = 99;
            _autoMesRequestTask = null;
            AutoMarkingMesReady = false;
        }

        private void AutoResetMarkingProcess(string reason)
        {
            bool hadActiveState = AutoMarkingProcessIndex != 0 || IndexPatternAuto != 0 ||
                                  _autoMarkingCount != 0 || _autoMesRequestTask != null;
            PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
            PLC.Write.AutoBits[PlcDic.MarkingStart] = false;
            PLC.Write.AutoBits[PlcDic.Restart_Marking] = false;
            PLC.Write.AutoBits[PlcDic.MarkingComplete] = false;
            AutoMarkingProcessIndex = 0;
            IndexPatternAuto = 0;
            _autoMarkingCount = 0;
            _autoMesRequestTask = null;
            // Keep the MES block after the first face; release it after the opposite face.
            if (hadActiveState && _autoMarkingSurface != _autoMesDataSurface)
                AutoMarkingMesReady = false;
            if (hadActiveState)
                WriteLogPC(LogType.Main, "Auto Marking", reason);
        }



        /// <summary>
        /// Returns live Auto process status for the Main dashboard:
        /// overall process, Fiducial, Marking and Check Code.
        /// </summary>
        public string[] GetAutoProcessDashboardStatus()
        {
            Func<string, string> T = LanguageManager.TranslateText;
            string surface = PLC.Read.AutoBits[PlcDic.CheckBottom] ? "BOT" : "TOP";
            string fidSurface = _autoFiducialSurface == LaserSettingLayout.LaserSurface.Bot ? "BOT" : "TOP";
            string markSurface = _autoMarkingSurface == LaserSettingLayout.LaserSurface.Bot ? "BOT" : "TOP";
            string codeSurface = _autoCodeSurface == LaserSettingLayout.LaserSurface.Bot ? "BOT" : "TOP";

            string fid = _autoFiducialState == 0 ? T("Idle") :
                _autoFiducialState == 10 ? T("Waiting for VisionMaster / camera") :
                _autoFiducialState == 20 ? T("Waiting for PLC to release Start") :
                _autoFiducialState == 30 ? T("Completed - waiting for PLC request release") : T("Error");

            string marking = AutoMarkingProcessIndex == 0 ? T("Idle") :
                AutoMarkingProcessIndex == 5 ? T("Preparing Marking data") :
                AutoMarkingProcessIndex == 10 ? T("Preparing coordinates") :
                AutoMarkingProcessIndex == 15 ? T("Waiting for printer connection") :
                AutoMarkingProcessIndex == 16 ? T("Waiting for PLC data confirmation") :
                AutoMarkingProcessIndex == 17 ? T("Sending Start Marking command") :
                AutoMarkingProcessIndex == 20 ? T("Waiting for PLC Marking completion") :
                AutoMarkingProcessIndex == 21 ? T("Waiting for PLC to release MarkingOneDone") :
                AutoMarkingProcessIndex == 25 ? T("Moving to next position") :
                AutoMarkingProcessIndex == 30 ? T("All positions completed") :
                AutoMarkingProcessIndex == 35 ? T("Waiting for PLC completion confirmation") :
                AutoMarkingProcessIndex == 55 ? T("Completed - waiting for PLC request release") : T("Error");

            string code = _autoCheckCodeState == 0 ? T("Idle") :
                _autoCheckCodeState == 10 ? T("Preparing inspection coordinates") :
                _autoCheckCodeState == 15 ? T("Waiting for PLC capture / scan request") :
                _autoCheckCodeState == 20 ? T("Waiting for VisionMaster result") :
                _autoCheckCodeState == 25 ? T("Waiting for PLC to release StartCheckCode") :
                _autoCheckCodeState == 50 ? T("Preparing to send data to MES") :
                _autoCheckCodeState == 55 ? T("Waiting for MES acknowledgement") :
                _autoCheckCodeState == 60 ? T("Completed - waiting for PLC request release") : T("Error");

            string active = T("No Auto process is active");
            string detail = T("Waiting for PLC request");
            if (_autoFiducialState != 0 && _autoFiducialState != 30)
            {
                active = T("AUTO FIDUCIAL"); detail = fid;
            }
            else if (AutoMarkingProcessIndex != 0 && AutoMarkingProcessIndex != 55)
            {
                active = T("AUTO MARKING"); detail = marking;
            }
            else if (_autoCheckCodeState != 0 && _autoCheckCodeState != 60)
            {
                active = T("AUTO CHECK CODE"); detail = code;
            }
            else if (IndexProcessAutoScan != 0)
            {
                active = T("AUTO SCAN IMAGE");
                detail = T("Processing Scan Image step:") + " " + IndexProcessAutoScan;
            }

            return new[]
            {
                active + Environment.NewLine + detail + Environment.NewLine + T("PLC selected surface:") + " " + surface,
                T("AUTO FIDUCIAL") + " [" + fidSurface + "]" + Environment.NewLine + fid +
                    Environment.NewLine + T("Point:") + " " + _autoFiducialIndex + "/" + _autoFiducialCount,
                T("AUTO MARKING") + " [" + markSurface + "]" + Environment.NewLine + marking +
                    Environment.NewLine + T("Position:") + " " + (IndexPatternAuto + 1) + "/" + _autoMarkingCount,
                T("AUTO CHECK CODE") + " [" + codeSurface + "]" + Environment.NewLine + code +
                    Environment.NewLine + T("Position:") + " " + (_autoCodeIndex + 1) + "/" + _autoCodeCount
            };
        }

        private void AutoResetCheckCodeProcess()
        {
            _autoCheckCodeState = 0;
            _autoCodeIndex = 0;
            _autoCodeCount = 0;
            _autoCodeLastQr = "";
            _autoCodeQrQueue.Clear();
            _autoCodeMesSendIndex = 0;
            _autoCodeScanQr = "";
            _autoCodeExpectedPrint = "";
            _autoCodeActualScan = "";
            _autoCodeMesSendTask = null;
            _autoCodeAllOk = true;
            Interlocked.Exchange(ref _autoCodeCapturePending, 0);
            Interlocked.Exchange(ref _autoCodeCaptureDone, 0);
            try
            {
                PLC.Write.AutoBits[PlcDic.CheckCodeOneDone] = false;
                PLC.Write.AutoBits[PlcDic.CheckCodeALLDone] = false;
                PLC.Write.AutoBits[PlcDic.Result_Code_Exists] = false;
                PLC.Write.AutoBits[PlcDic.WriteDataToPlcDone] = false;
            }
            catch { }
        }

        private void AutoResetFiducialProcess()
        {
            _autoFiducialState = 0;
            _autoFiducialPreviousStart = false;
            _autoFiducialIndex = 0;
            _autoFiducialCount = 0;
            _autoFiducialResults.Clear();
            _autoFiducialFailed = false;
            _autoFiducialOwnsCamera = false;
            if (_VisionSystem != null && _VisionSystem.Length > 0 && _VisionSystem[0] != null)
            {
                _VisionSystem[0].TriggerOne = false;
                _VisionSystem[0].FinishTrigger = false;
                _VisionSystem[0].TriggerIndex = _autoFiducialPreviousVisionIndex;
            }
            try
            {
                PLC.Write.AutoBits[PlcDic.CheckFiducialOneDone] = false;
                PLC.Write.AutoBits[PlcDic.CheckFiducialALLDone] = false;
                PLC.Write.AutoBits[PlcDic.ResultFace_Corrrect] = false;
            }
            catch { }
        }

        #endregion AUTO LASER MARKING - SHARED CORE

        #region Variables
        //Các biến test máy
        public static bool IsTestNoPLC = true;
        public static bool[] IsTestNoCam = new bool[4];
        public static bool IsTestNoPrint = true;
        public static bool IsTestNoScanner = false;
        public static bool IsTestNoMes = true;
        private string filePath;
        // Các form
        public Main formMain;
        public Model formModel;
        public FormIO formIO;
        public FormOption formOption;
        public Login FormLogin;
        bool Language = false;
        private static Color OKColor = Color.FromArgb(57, 196, 129);
        private static Color NGColor = Color.FromArgb(255, 130, 130);
        //Các thiết bị
        //PLC
        public PLCCommunication PLC = new PLCCommunication();
        private IPlc[] PLCDevice = new IPlc[2];

        public static int threadSleepTime = 5;
        private static int NumberWritePLC = 2;
        private static int NumberWriteWPLC = 30;//Max == 123
        private static ushort[] DataWritePLC;
        private static ushort[] DataWriteWPLC;
        private static ushort[] DataArray2;
        private Stopwatch StopwatchReadPLC = new Stopwatch();
        private Stopwatch StopwatchWritePLC = new Stopwatch();

        //SCanner
        public SerialPort Matrix220 = new SerialPort();
        private string TimeReadPLC;
        private string TimeWritePLC;
        private bool interval = false;
        public string CurrentLotNo = "";

        public enum LogType
        {
            Main,
            Mes,
            PLC,
            Vision
        }

        //Các biến khác
        private Thread trd;
        private Thread threadCam1;
        private readonly object _visionRuntimeSync = new object();
        private readonly object _cameraCallbackSync = new object();
        private volatile bool _shutdownRequested = false;
        private bool _closingConfirmed = false;
        public WordConvert _WordConvert = new WordConvert();
        public int IndexFormShowing = 0;
        //Sản Lượng
        //Camera
        public int NumberOfCamera = 1;
        public int[] ProcessIndex = new int[3];
        public string ProcessStepName = "";
        int ProcessIndex2;
        public string ProcessStepName2 = "";
        public bool IsDualProduct = false;
        public class TrayCellData
        {
            public bool? ResultA { get; set; }
            public bool? ResultB { get; set; }
        }

        public enum ResultVision
        {
            Wait,
            Error,
            NG,
            OK
        }
        public class ImageInfo
        {
            public Bitmap Image { get; set; }
            public Coordinate Coordinate { get; set; }
        }
        public VisionSystem[] _VisionSystem = new VisionSystem[3];
        public int ModelNoInternal = 999;
        //AutoMode
        public enum ModeMachine
        {
            Manual,
            Teaching,
            Auto
        }
        private List<Panel> PanelCamStatus = new List<Panel>();
        public ModeMachine MachineMode = ModeMachine.Manual;
        private int CountCheckPLC_On = 0;
        public bool[] IsCamRunContinous = { false, false, false, false };
        public bool[] IsLiveCam = { false, false, false, false };
        public int[] CamJigNo;
        public int[] CamPartNo;
        //Giao diện
        private int[] ErrorListCount = new int[2];
        private bool[] IsReadErrorList = new bool[2];
        private string[,] ErrorListContent1 = new string[2, 300];
        private string[,] ErrorListContent2 = new string[2, 300];
        public int[] CurrentErrorWord1 = new int[14];
        public int[] CurrentErrorWord2 = new int[14];
        Color TabControlBackColorON = Color.FromArgb(128, 128, 255);
        Color TabControlBackColorOFF = Color.FromArgb(45, 45, 55);
        private int CountStartThread = 0;
        private int CountIntervalTimer1 = 0;
        #endregion Variables
    }
}
