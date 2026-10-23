# Ubuntu 服务器部署目录

GitHub Actions 会把部署文件复制到：

```text
/home/quant/
  docker-compose.yml
  .env
  artifacts/SupportResistancePendingBot.algo
  secrets/ctrader-cli.pwd
  ctrader-data/
```

运行：

```bash
cd /home/quant
docker compose pull
docker compose up -d
```

查看日志：

```bash
docker compose logs -f --tail=200
```

停止：

```bash
docker compose down
```

镜像为 Spotware 官方无 GUI Linux 镜像：

```text
ghcr.io/spotware/ctrader-console:5.9.11
```

无端口监听。密码文件权限必须为 `600`。