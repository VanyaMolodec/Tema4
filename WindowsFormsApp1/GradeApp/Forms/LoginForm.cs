using System;
using System.Windows.Forms;
using GradeApp.DAL;
using Label = System.Windows.Forms.Label;

namespace GradeApp.Forms
{
    /// <summary>Экран входа: проверка логина и пароля через DAL.</summary>
    public class LoginForm : Form
    {
        private readonly TextBox _txtLogin = new TextBox { Left = 130, Top = 20, Width = 180 };
        private readonly TextBox _txtPassword = new TextBox { Left = 130, Top = 55, Width = 180, UseSystemPasswordChar = true };
        private readonly Database _db = new Database();

        public LoginForm()
        {
            Text = "Вход — Учёт успеваемости";
            Size = new System.Drawing.Size(360, 190);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(new Label { Text = "Логин:", Left = 30, Top = 23, AutoSize = true });
            Controls.Add(_txtLogin);
            Controls.Add(new Label { Text = "Пароль:", Left = 30, Top = 58, AutoSize = true });
            Controls.Add(_txtPassword);
            var btn = new Button { Text = "Войти", Left = 130, Top = 95, Width = 180 };
            btn.Click += (s, e) => Login();
            AcceptButton = btn;
            Controls.Add(btn);
        }

        private void Login()
        {
            System.Tuple<string, string> user;
            try { user = _db.Authenticate(_txtLogin.Text.Trim(), _txtPassword.Text); }
            catch (System.Exception ex)
            {
                MessageBox.Show("Не удалось прочитать файл данных: " + ex.Message, "Ошибка данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (user == null)
            {
                MessageBox.Show("Неверный логин или пароль.", "Ошибка входа",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Hide();
            MessageBox.Show("Добро пожаловать, " + user.Item1 + " (" + user.Item2 + ")");
            var main = new StudentsForm(user.Item2);
            main.ShowDialog();
            Close();
        }
    }
}
