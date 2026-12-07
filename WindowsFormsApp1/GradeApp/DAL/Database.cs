using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GradeApp.DAL
{
    /// <summary>Модуль доступа к данным (DAL). Данные хранятся в локальном текстовом файле
    /// Data\database.txt рядом с программой; при первом запуске файл создаётся с тестовыми данными.</summary>
    public class Database
    {
        private class User { public string Login, Password, FullName, Role; }
        private class Group { public int Id; public string Name; }
        private class Student { public int Id, GroupId; public string LastName, FirstName; public DateTime BirthDate; }
        private class Subject { public int Id; public string Name; }
        private class Grade { public int Id, StudentId, SubjectId, Value; public DateTime Date; }

        private readonly string _path;
        private readonly object _lock = new object();

        private List<User> _users = new List<User>();
        private List<Group> _groups = new List<Group>();
        private List<Student> _students = new List<Student>();
        private List<Subject> _subjects = new List<Subject>();
        private List<Grade> _grades = new List<Grade>();

        private const string DateFormat = "yyyy-MM-dd";

        public Database()
        {
            _path = Path.Combine(AppContext.BaseDirectory, "Data", "database.txt");
        }

        // ---------- Аутентификация ----------

        /// <summary>Аутентификация пользователя по логину и паролю: (ФИО, роль) или null.</summary>
        public Tuple<string, string> Authenticate(string login, string password)
        {
            lock (_lock)
            {
                Load();
                var u = _users.FirstOrDefault(x => x.Login == login && x.Password == password);
                return u == null ? null : Tuple.Create(u.FullName, u.Role);
            }
        }

        // ---------- Выборки ----------

        public DataTable GetGroups()
        {
            lock (_lock)
            {
                Load();
                var t = new DataTable();
                t.Columns.Add("Id", typeof(int));
                t.Columns.Add("Name", typeof(string));
                foreach (var g in _groups.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                    t.Rows.Add(g.Id, g.Name);
                return t;
            }
        }

        public DataTable GetSubjects()
        {
            lock (_lock)
            {
                Load();
                var t = new DataTable();
                t.Columns.Add("Id", typeof(int));
                t.Columns.Add("Name", typeof(string));
                foreach (var s in _subjects.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
                    t.Rows.Add(s.Id, s.Name);
                return t;
            }
        }

        public DataTable GetStudents(int? groupId = null)
        {
            lock (_lock)
            {
                Load();
                var t = new DataTable();
                t.Columns.Add("Id", typeof(int));
                t.Columns.Add("LastName", typeof(string));
                t.Columns.Add("FirstName", typeof(string));
                t.Columns.Add("BirthDate", typeof(DateTime));
                t.Columns.Add("GroupId", typeof(int));
                t.Columns.Add("GroupName", typeof(string));
                var q = _students.AsEnumerable();
                if (groupId.HasValue) q = q.Where(s => s.GroupId == groupId.Value);
                foreach (var s in q.OrderBy(x => x.LastName, StringComparer.CurrentCultureIgnoreCase))
                {
                    var g = _groups.FirstOrDefault(x => x.Id == s.GroupId);
                    t.Rows.Add(s.Id, s.LastName, s.FirstName, s.BirthDate, s.GroupId, g == null ? "" : g.Name);
                }
                return t;
            }
        }

        public DataTable GetGradesFull()
        {
            lock (_lock)
            {
                Load();
                var t = new DataTable();
                t.Columns.Add("Id", typeof(int));
                t.Columns.Add("Student", typeof(string));
                t.Columns.Add("GroupName", typeof(string));
                t.Columns.Add("Subject", typeof(string));
                t.Columns.Add("GradeValue", typeof(int));
                t.Columns.Add("GradeDate", typeof(DateTime));
                var rows = new List<object[]>();
                foreach (var g in _grades)
                {
                    var s = _students.FirstOrDefault(x => x.Id == g.StudentId);
                    var sub = _subjects.FirstOrDefault(x => x.Id == g.SubjectId);
                    if (s == null || sub == null) continue;
                    var gr = _groups.FirstOrDefault(x => x.Id == s.GroupId);
                    rows.Add(new object[] { g.Id, s.LastName + " " + s.FirstName, gr == null ? "" : gr.Name, sub.Name, g.Value, g.Date });
                }
                foreach (var r in rows.OrderBy(x => (string)x[1], StringComparer.CurrentCultureIgnoreCase))
                    t.Rows.Add(r);
                return t;
            }
        }

        public DataTable GetAverageGrades()
        {
            lock (_lock)
            {
                Load();
                var t = new DataTable();
                t.Columns.Add("Student", typeof(string));
                t.Columns.Add("AverageGrade", typeof(double));
                var q = from g in _grades
                        join s in _students on g.StudentId equals s.Id
                        group g by new { s.LastName, s.FirstName } into grp
                        orderby grp.Key.LastName + " " + grp.Key.FirstName
                        select new { Name = grp.Key.LastName + " " + grp.Key.FirstName, Avg = grp.Average(x => (double)x.Value) };
                foreach (var r in q) t.Rows.Add(r.Name, r.Avg);
                return t;
            }
        }

        // ---------- Изменение данных ----------

        /// <summary>Добавляет студента и возвращает его идентификатор.</summary>
        public int AddStudent(int groupId, string lastName, string firstName, DateTime birthDate)
        {
            lock (_lock)
            {
                Load();
                CheckStudent(groupId, lastName, firstName, birthDate);
                int id = _students.Count == 0 ? 1 : _students.Max(x => x.Id) + 1;
                _students.Add(new Student { Id = id, GroupId = groupId, LastName = lastName, FirstName = firstName, BirthDate = birthDate.Date });
                Save();
                return id;
            }
        }

        /// <summary>Обновляет данные студента.</summary>
        public void UpdateStudent(int id, int groupId, string lastName, string firstName, DateTime birthDate)
        {
            lock (_lock)
            {
                Load();
                var s = _students.FirstOrDefault(x => x.Id == id);
                if (s == null) throw new InvalidOperationException("Студент не найден.");
                CheckStudent(groupId, lastName, firstName, birthDate);
                s.GroupId = groupId; s.LastName = lastName; s.FirstName = firstName; s.BirthDate = birthDate.Date;
                Save();
            }
        }

        /// <summary>Удаляет студента; его оценки удаляются каскадно.</summary>
        public void DeleteStudent(int id)
        {
            lock (_lock)
            {
                Load();
                _students.RemoveAll(x => x.Id == id);
                _grades.RemoveAll(x => x.StudentId == id);
                Save();
            }
        }

        /// <summary>Ставит оценку (вставка или замена существующей по паре студент–предмет).</summary>
        public void SetGrade(int studentId, int subjectId, int grade)
        {
            lock (_lock)
            {
                Load();
                if (grade < 2 || grade > 5) throw new ArgumentException("Оценка должна быть от 2 до 5.");
                if (!_students.Any(x => x.Id == studentId)) throw new InvalidOperationException("Студент не найден.");
                if (!_subjects.Any(x => x.Id == subjectId)) throw new InvalidOperationException("Предмет не найден.");
                var g = _grades.FirstOrDefault(x => x.StudentId == studentId && x.SubjectId == subjectId);
                if (g != null) { g.Value = grade; g.Date = DateTime.Today; }
                else
                {
                    int id = _grades.Count == 0 ? 1 : _grades.Max(x => x.Id) + 1;
                    _grades.Add(new Grade { Id = id, StudentId = studentId, SubjectId = subjectId, Value = grade, Date = DateTime.Today });
                }
                Save();
            }
        }

        private void CheckStudent(int groupId, string lastName, string firstName, DateTime birthDate)
        {
            if (!_groups.Any(x => x.Id == groupId)) throw new InvalidOperationException("Группа не найдена.");
            if (string.IsNullOrWhiteSpace(lastName) || string.IsNullOrWhiteSpace(firstName))
                throw new ArgumentException("Фамилия и имя не могут быть пустыми.");
            if (birthDate.Date <= new DateTime(1990, 1, 1) || birthDate.Date > DateTime.Today)
                throw new ArgumentException("Некорректная дата рождения.");
        }

        // ---------- Работа с файлом ----------

        private static string Clean(string s)
        {
            return (s ?? "").Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        }

        private void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Локальная база данных «Учёт успеваемости». Поля разделены символом |.");
            sb.AppendLine("# Файл можно править вручную в текстовом редакторе (в кодировке UTF-8).");
            sb.AppendLine("[Users]  # Логин|Пароль|ФИО|Роль");
            foreach (var u in _users) sb.AppendLine(string.Join("|", Clean(u.Login), Clean(u.Password), Clean(u.FullName), Clean(u.Role)));
            sb.AppendLine("[Groups]  # Id|Название");
            foreach (var g in _groups) sb.AppendLine(g.Id + "|" + Clean(g.Name));
            sb.AppendLine("[Students]  # Id|GroupId|Фамилия|Имя|ДатаРождения");
            foreach (var s in _students)
                sb.AppendLine(string.Join("|", s.Id, s.GroupId, Clean(s.LastName), Clean(s.FirstName), s.BirthDate.ToString(DateFormat, CultureInfo.InvariantCulture)));
            sb.AppendLine("[Subjects]  # Id|Название");
            foreach (var s in _subjects) sb.AppendLine(s.Id + "|" + Clean(s.Name));
            sb.AppendLine("[Grades]  # Id|StudentId|SubjectId|Оценка|Дата");
            foreach (var g in _grades)
                sb.AppendLine(string.Join("|", g.Id, g.StudentId, g.SubjectId, g.Value, g.Date.ToString(DateFormat, CultureInfo.InvariantCulture)));

            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            File.Copy(tmp, _path, true);
            File.Delete(tmp);
        }

        private void Load()
        {
            if (!File.Exists(_path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                Seed();
                Save();
                return;
            }
            var users = new List<User>(); var groups = new List<Group>(); var students = new List<Student>();
            var subjects = new List<Subject>(); var grades = new List<Grade>();
            string section = null;
            int lineNo = 0;
            foreach (var raw in File.ReadAllLines(_path, Encoding.UTF8))
            {
                lineNo++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                if (line.StartsWith("["))
                {
                    int end = line.IndexOf(']');
                    if (end < 0) throw new FormatException("Файл данных, строка " + lineNo + ": нет закрывающей скобки.");
                    section = line.Substring(1, end - 1);
                    continue;
                }
                var p = line.Split('|');
                try
                {
                    switch (section)
                    {
                        case "Users": users.Add(new User { Login = p[0], Password = p[1], FullName = p[2], Role = p[3] }); break;
                        case "Groups": groups.Add(new Group { Id = int.Parse(p[0]), Name = p[1] }); break;
                        case "Students":
                            students.Add(new Student
                            {
                                Id = int.Parse(p[0]), GroupId = int.Parse(p[1]), LastName = p[2], FirstName = p[3],
                                BirthDate = DateTime.ParseExact(p[4], DateFormat, CultureInfo.InvariantCulture)
                            }); break;
                        case "Subjects": subjects.Add(new Subject { Id = int.Parse(p[0]), Name = p[1] }); break;
                        case "Grades":
                            grades.Add(new Grade
                            {
                                Id = int.Parse(p[0]), StudentId = int.Parse(p[1]), SubjectId = int.Parse(p[2]), Value = int.Parse(p[3]),
                                Date = DateTime.ParseExact(p[4], DateFormat, CultureInfo.InvariantCulture)
                            }); break;
                    }
                }
                catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException)
                {
                    throw new FormatException("Файл данных database.txt, строка " + lineNo + ": неверный формат записи.");
                }
            }
            _users = users; _groups = groups; _students = students; _subjects = subjects; _grades = grades;
        }

        private void Seed()
        {
            _users = new List<User>
            {
                new User { Login = "admin", Password = "admin123", FullName = "Администратор системы", Role = "Администратор" },
                new User { Login = "teacher", Password = "teach123", FullName = "Гоголев В. Э.", Role = "Преподаватель" }
            };
            _groups = new List<Group> { new Group { Id = 1, Name = "ИС-41" }, new Group { Id = 2, Name = "ИС-42" } };
            _students = new List<Student>
            {
                new Student { Id = 1, GroupId = 1, LastName = "Иванов", FirstName = "Пётр", BirthDate = new DateTime(2005, 3, 12) },
                new Student { Id = 2, GroupId = 1, LastName = "Смирнова", FirstName = "Анна", BirthDate = new DateTime(2005, 7, 1) },
                new Student { Id = 3, GroupId = 2, LastName = "Кузнецов", FirstName = "Илья", BirthDate = new DateTime(2004, 11, 23) },
                new Student { Id = 4, GroupId = 2, LastName = "Орлова", FirstName = "Мария", BirthDate = new DateTime(2005, 1, 15) }
            };
            _subjects = new List<Subject>
            {
                new Subject { Id = 1, Name = "Программирование" },
                new Subject { Id = 2, Name = "Базы данных" },
                new Subject { Id = 3, Name = "Архитектура ЭВМ" }
            };
            _grades = new List<Grade>
            {
                new Grade { Id = 1, StudentId = 1, SubjectId = 1, Value = 5, Date = new DateTime(2026, 10, 10) },
                new Grade { Id = 2, StudentId = 1, SubjectId = 2, Value = 4, Date = new DateTime(2026, 10, 12) },
                new Grade { Id = 3, StudentId = 2, SubjectId = 1, Value = 4, Date = new DateTime(2026, 10, 10) },
                new Grade { Id = 4, StudentId = 3, SubjectId = 2, Value = 3, Date = new DateTime(2026, 10, 11) },
                new Grade { Id = 5, StudentId = 4, SubjectId = 3, Value = 5, Date = new DateTime(2026, 10, 13) }
            };
        }
    }
}
