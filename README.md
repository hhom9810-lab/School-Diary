# Мой дневник / Рӯзномаи ман

Электронный школьный дневник: ASP.NET Core 8 + Entity Framework Core (SQLite) + HTML/CSS/JS.
Языки интерфейса: таджикский и русский.

## Запуск
1. Visual Studio 2022 с компонентом «ASP.NET и веб-разработка» (или .NET 8 SDK).
2. Открыть `SchoolDiary.sln`, нажать F5. Либо: `dotnet run --project SchoolDiary.Web`.
3. При первой сборке нужен интернет (пакет NuGet). При первом запуске создаётся `diary.db` — подождите.
4. Открыть http://localhost:5080

## Демо-учётные записи
| Роль | Логин | Пароль |
|---|---|---|
| Администратор | admin | admin123 |
| Директор | director | director123 |
| Учитель | teacher1 … teacher40 | teacher123 |
| Ученик | student1 … student500 | student123 |
| Родитель | parent1 … parent100 | parent123 |

Перед реальным использованием смените пароли, поставьте `Demo:ShowAccounts: false` в `appsettings.json` и включите HTTPS.

## Настройки
* Даты четвертей: `Services/SchoolCalendar.cs`.
* Начальные данные: `Data/Seeder.cs`. Чтобы создать базу заново — удалите `diary.db`.
* Тексты на двух языках: `wwwroot/js/i18n.js`.
