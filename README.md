# 海克斯搭档

面向 Windows 11 64 位的国服海克斯大乱斗构筑助手。核心流程是从三个海克斯比较当前收益和后续联动，再根据已选项、背包和金币规划购买。常规推荐在本机运行。

**下载即用**　[下载 Windows 单文件版](https://github.com/404-HuJunJian/HexMate/releases/download/v0.1.1/HexMate-v0.1.1-win-x64.exe) 后双击启动。也可以下载 [带中文说明的 ZIP](https://github.com/404-HuJunJian/HexMate/releases/download/v0.1.1/HexMate-v0.1.1-win-x64.zip)，解压后运行 `海克斯搭档.exe`。无需安装 SDK、Python 或数据库，无需管理员权限、游戏账号或 AI 密钥。

安装包位于 [GitHub Releases](https://github.com/404-HuJunJian/HexMate/releases)。私有仓库的下载需要先登录有访问权限的 GitHub 账号。本地构建产物位于 `dist` 目录。

![桌面推荐示例](./docs/首页预览.png)

## 先试一局

1. 先体验首页的模拟选择，再点「选择我的英雄」，搜索中文、拼音首字母或常用昵称。
2. 点击三个候选空位输入名称，或按 `Ctrl + O` 读取截图、`Ctrl + V` 粘贴图片。点击卡片名称可纠错，详情能看到装备前提和完整联动。
3. 在游戏里自行做出选择，在助手里点「选了这张」。同步背包和余额后查看「完整路线」。`Ctrl + Z` 撤销刚才的修改。
4. 左下角「连接游戏」可选。国服本机接口、真实对局截图与独占全屏兼容性尚待验证。可直接使用本地截图或手动模式。

[快速开始](./docs/快速开始.txt) · [产品需求](./docs/产品需求文档.md) · [验收清单](./docs/验收清单.md) · [开发和验证](./docs/开发和验证.md)

### 使用边界

- 支持常规 KIWI 中文资料。双评分为机制与流派适配估算，不代表胜率。候选池、装备价格和技能判定以国服版本为准。
- 游戏便签提供静态条件和流派资料。真实对局的评分与实时购买分析保留在桌面。助手不自动操作游戏。
- 个人数据位于 `%LOCALAPPDATA%\HexMate`。个人自用版没有代码签名。请从可信来源取得，分发前核验 [SHA-256](https://github.com/404-HuJunJian/HexMate/releases/download/v0.1.1/SHA256.txt)。
- 未配置时不调用远程模型。手动分析会预览提交内容，服务商可能收费。

### 素材和许可

游戏资料来自 [Riot Data Dragon](https://developer.riotgames.com/docs/lol) 和 [CommunityDragon](https://www.communitydragon.org/)。程序内「知识库」包含[第三方许可](./src/HexMate/Assets/Notices.txt)。

海克斯搭档 was created under Riot Games' “Legal Jibber Jabber” policy using assets owned by Riot Games. Riot Games does not endorse or sponsor this project.
