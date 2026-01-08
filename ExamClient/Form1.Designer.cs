namespace ExamClient
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            lblTitle = new Label();
            txtHost = new TextBox();
            btnLogin = new Button();
            gridExams = new DataGridView();
            flpQuestions = new FlowLayoutPanel();
            txtPass = new TextBox();
            txtUser = new TextBox();
            btnStart = new Button();
            rtbChat = new RichTextBox();
            btnLoadExams = new Button();
            btnSubmit = new Button();
            lblTimer = new Label();
            txtChat = new TextBox();
            btnSend = new Button();
            btnUploadTxt = new Button();
            btnOpenCloseExam = new Button();
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
            label4 = new Label();
            ((System.ComponentModel.ISupportInitialize)gridExams).BeginInit();
            SuspendLayout();
            // 
            // lblTitle
            // 
            lblTitle.Location = new Point(423, 9);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(241, 54);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "Title";
            // 
            // txtHost
            // 
            txtHost.Location = new Point(129, 12);
            txtHost.Name = "txtHost";
            txtHost.Size = new Size(148, 27);
            txtHost.TabIndex = 1;
            txtHost.Text = "127.0.0.1";
            // 
            // btnLogin
            // 
            btnLogin.Location = new Point(298, 12);
            btnLogin.Name = "btnLogin";
            btnLogin.Size = new Size(119, 29);
            btnLogin.TabIndex = 2;
            btnLogin.Text = "Login";
            btnLogin.UseVisualStyleBackColor = true;
            // 
            // gridExams
            // 
            gridExams.AllowUserToResizeColumns = false;
            gridExams.AllowUserToResizeRows = false;
            gridExams.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridExams.BackgroundColor = SystemColors.ControlDarkDark;
            gridExams.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            gridExams.Location = new Point(12, 131);
            gridExams.Name = "gridExams";
            gridExams.ReadOnly = true;
            gridExams.RowHeadersVisible = false;
            gridExams.RowHeadersWidth = 51;
            gridExams.Size = new Size(576, 364);
            gridExams.TabIndex = 3;
            // 
            // flpQuestions
            // 
            flpQuestions.AutoScroll = true;
            flpQuestions.FlowDirection = FlowDirection.TopDown;
            flpQuestions.Location = new Point(685, 9);
            flpQuestions.Name = "flpQuestions";
            flpQuestions.Size = new Size(736, 821);
            flpQuestions.TabIndex = 4;
            flpQuestions.WrapContents = false;
            // 
            // txtPass
            // 
            txtPass.Location = new Point(129, 78);
            txtPass.Name = "txtPass";
            txtPass.Size = new Size(148, 27);
            txtPass.TabIndex = 7;
            // 
            // txtUser
            // 
            txtUser.Location = new Point(129, 45);
            txtUser.Name = "txtUser";
            txtUser.Size = new Size(148, 27);
            txtUser.TabIndex = 6;
            // 
            // btnStart
            // 
            btnStart.Location = new Point(12, 520);
            btnStart.Name = "btnStart";
            btnStart.Size = new Size(165, 42);
            btnStart.TabIndex = 14;
            btnStart.Text = "Start";
            btnStart.UseVisualStyleBackColor = true;
            // 
            // rtbChat
            // 
            rtbChat.Location = new Point(12, 601);
            rtbChat.Name = "rtbChat";
            rtbChat.Size = new Size(576, 185);
            rtbChat.TabIndex = 5;
            rtbChat.Text = "";
            // 
            // btnLoadExams
            // 
            btnLoadExams.Location = new Point(298, 45);
            btnLoadExams.Name = "btnLoadExams";
            btnLoadExams.Size = new Size(119, 29);
            btnLoadExams.TabIndex = 8;
            btnLoadExams.Text = "Load Exams";
            btnLoadExams.UseVisualStyleBackColor = true;
            // 
            // btnSubmit
            // 
            btnSubmit.Location = new Point(298, 77);
            btnSubmit.Name = "btnSubmit";
            btnSubmit.Size = new Size(119, 29);
            btnSubmit.TabIndex = 9;
            btnSubmit.Text = "Submit";
            btnSubmit.UseVisualStyleBackColor = true;
            // 
            // lblTimer
            // 
            lblTimer.AutoSize = true;
            lblTimer.ForeColor = Color.Red;
            lblTimer.Location = new Point(546, 81);
            lblTimer.Name = "lblTimer";
            lblTimer.Size = new Size(42, 20);
            lblTimer.TabIndex = 10;
            lblTimer.Text = "Time";
            // 
            // txtChat
            // 
            txtChat.Location = new Point(12, 782);
            txtChat.Multiline = true;
            txtChat.Name = "txtChat";
            txtChat.Size = new Size(441, 48);
            txtChat.TabIndex = 12;
            // 
            // btnSend
            // 
            btnSend.Location = new Point(450, 782);
            btnSend.Name = "btnSend";
            btnSend.Size = new Size(138, 48);
            btnSend.TabIndex = 13;
            btnSend.Text = "Send";
            btnSend.UseVisualStyleBackColor = true;
            // 
            // btnUploadTxt
            // 
            btnUploadTxt.Location = new Point(219, 520);
            btnUploadTxt.Name = "btnUploadTxt";
            btnUploadTxt.Size = new Size(165, 42);
            btnUploadTxt.TabIndex = 15;
            btnUploadTxt.Text = "Upload";
            btnUploadTxt.UseVisualStyleBackColor = true;
            // 
            // btnOpenCloseExam
            // 
            btnOpenCloseExam.Location = new Point(423, 520);
            btnOpenCloseExam.Name = "btnOpenCloseExam";
            btnOpenCloseExam.Size = new Size(165, 42);
            btnOpenCloseExam.TabIndex = 17;
            btnOpenCloseExam.Text = "Open/CloseExam";
            btnOpenCloseExam.UseVisualStyleBackColor = true;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Location = new Point(12, 15);
            label1.Name = "label1";
            label1.Size = new Size(44, 20);
            label1.TabIndex = 18;
            label1.Text = "Cổng";
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Location = new Point(12, 48);
            label2.Name = "label2";
            label2.Size = new Size(107, 20);
            label2.TabIndex = 19;
            label2.Text = "Tên đăng nhập";
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Location = new Point(12, 81);
            label3.Name = "label3";
            label3.Size = new Size(70, 20);
            label3.TabIndex = 20;
            label3.Text = "Mật khẩu";
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Location = new Point(423, 81);
            label4.Name = "label4";
            label4.Size = new Size(126, 20);
            label4.TabIndex = 21;
            label4.Text = "Thời gian còn lại: ";
            // 
            // Form1
            // 
            AcceptButton = btnLogin;
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1422, 913);
            Controls.Add(label4);
            Controls.Add(label3);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(btnOpenCloseExam);
            Controls.Add(txtPass);
            Controls.Add(txtUser);
            Controls.Add(btnStart);
            Controls.Add(rtbChat);
            Controls.Add(btnUploadTxt);
            Controls.Add(btnSend);
            Controls.Add(txtChat);
            Controls.Add(lblTimer);
            Controls.Add(btnSubmit);
            Controls.Add(btnLoadExams);
            Controls.Add(flpQuestions);
            Controls.Add(gridExams);
            Controls.Add(btnLogin);
            Controls.Add(txtHost);
            Controls.Add(lblTitle);
            MaximizeBox = false;
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Form1";
            ((System.ComponentModel.ISupportInitialize)gridExams).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label lblTitle;
        private TextBox txtHost;
        private Button btnLogin;
        private DataGridView gridExams;
        private FlowLayoutPanel flpQuestions;
        private RichTextBox rtbChat;
        private TextBox txtUser;
        private TextBox txtPass;
        private Button btnLoadExams;
        private Button btnSubmit;
        private Label lblTimer;
        private TextBox txtChat;
        private Button btnSend;
        private Button btnStart;
        private Button btnUploadTxt;
        private Button btnOpenCloseExam;
        private Label label1;
        private Label label2;
        private Label label3;
        private Label label4;
    }
}
