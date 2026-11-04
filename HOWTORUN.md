# How To Run

Clone the repo with `git clone <repo_ssh/http>`
`dotnet add package Microsoft.EntityFrameworkCore.Sqlite`
`dotnet add package Microsoft.EntityFrameworkCore.Design`
From Project Root, run app with `dotnet run`

## Run with Docker

1. Build the Docker image:
   ```bash
   docker build -t campus-canteen .
   ```

2. Run the container:
   ```bash
   docker run -p 10000:10000 campus-canteen
   ```

3. Open `http://localhost:10000/` (redirects automatically to Swagger UI).

## Deploy to Render

1. Create a new **Web Service** on Render connected to this repository.
2. Select **Docker** as the environment (Render will automatically detect `Dockerfile`).
3. Render automatically injects `PORT=10000` (detected from `EXPOSE 10000` in `Dockerfile`).
4. (Optional) Set environment variable `recreate-db=true` if you want the database to automatically seed with initial data on startup.
5. (Optional) For persistent data across restarts, attach a **Persistent Disk** on Render and set environment variable:
   `ConnectionStrings__DefaultConnection=Data Source=/data/campus_canteen.db` (mount path `/data`).

Postman Collection > `CampusCanteenAPI.postman_collection.json`
