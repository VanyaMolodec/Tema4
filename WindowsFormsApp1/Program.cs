using System;
using System.Windows.Forms;
using GradeApp.Forms;
using Application = System.Windows.Forms.Application;

namespace GradeApp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new LoginForm());
        }
    }
}
