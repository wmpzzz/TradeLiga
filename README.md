# TradeLiga

Учебный маркетплейс игровых товаров на ASP.NET Core MVC и PostgreSQL. Расчёты выполняются в демо-рублях.

## Локальный запуск

Нужны .NET SDK 10 и PostgreSQL. Выполните команды из каталога TradeLiga с файлом TradeLiga.csproj. Укажите адрес своей базы и данные пользователя PostgreSQL.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=tradeliga;Username=postgres;Password=YOUR_PASSWORD"
dotnet ef database update -- --environment Development
dotnet run --launch-profile https
```

Для миграций нужен инструмент `dotnet-ef` версии 10. Если команда `dotnet ef` ещё не установлена, выполните `dotnet tool install --global dotnet-ef --version "10.*"`.

## Данные для демонстрации

После применения миграций к учебной базе выполните из папки проекта

```powershell
dotnet run --launch-profile https -- --seed-demo-accounts
dotnet run --launch-profile https -- --seed-demo-lots
```

Первая команда создаёт покупателя `buyer@test.com`, продавца `seller@test.com`, модератора `moderator@test.com` и администратора `admin@test.com` в среде Development. Для каждого нового аккаунта команда один раз выводит отдельный случайный пароль. Сохраните пароли для входа. При совпадении ника или адреса команда пропускает аккаунт, сохраняя его пароль и роли. Для просмотра каталога в роли гостя откройте сайт в приватном окне браузера.

Вторая команда добавляет учебные лоты продавцу `seller@test.com` с ролью Seller. Её можно запускать повторно.

## Как показать сделку на защите

1. Войдите под `seller@test.com`, откройте `/Lots/Create` и создайте лот за 150 демо-рублей. Выберите игру и прикрепите обложку.
2. Войдите под `moderator@test.com` и одобрите этот лот на странице `/Moderation`. В приватном окне откройте главную страницу и найдите его через поиск.
3. Под `buyer@test.com` откройте лот и нажмите «Купить за демо-рубли». У нового покупателя на балансе 1000 ₽. После покупки останется 850 ₽. Откроется переписка с продавцом.
4. Под продавцом откройте продажу через профиль, отправьте сообщение покупателю и отметьте заказ выполненным. Под покупателем откройте карточку сделки из чата, подтвердите получение и оставьте отзыв.
5. Откройте публичную страницу продавца из лота. Там появятся отзыв покупателя и завершённая продажа. Если у продавца до сделки было 1000 ₽ и других операций не проводили, баланс составит 1150 ₽.

## Подтверждение регистрации по почте

Чтобы новые пользователи подтверждали адрес шестизначным кодом, настройте SMTP с поддержкой STARTTLS. Для локальной разработки укажите параметры через User Secrets.

```powershell
dotnet user-secrets set "RegistrationMail:Host" "smtp.example.org"
dotnet user-secrets set "RegistrationMail:Port" "587"
dotnet user-secrets set "RegistrationMail:From" "tradeliga@example.org"
dotnet user-secrets set "RegistrationMail:Username" "YOUR_SMTP_USER"
dotnet user-secrets set "RegistrationMail:Password" "YOUR_SMTP_PASSWORD"
dotnet user-secrets set "RegistrationMail:Enabled" "true"
```

На сервере эти параметры можно передать переменными окружения, заменив двоеточие двойным подчёркиванием. Код действует десять минут в браузере, из которого начата регистрация. Ожидающие регистрации хранятся в памяти одного экземпляра приложения. После его перезапуска регистрацию нужно начать заново. По умолчанию учебный проект допускает регистрацию без почтового сервера.
