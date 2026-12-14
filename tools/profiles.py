"""Reviewed roles, item paths and hero archetypes for the KIWI snapshot.
Numbers are identifiers, not win rates. The user can select a different path."""
# Key, friendly name, affinity list, core items in purchase order.
BUILDS = {
    'crit': ('暴击射手', '普攻 物理 暴击 攻速 远程', '6676 3006 3031 3046 3036 3072'),
    'onhit': ('攻速特效', '普攻 物理 特效 攻速', '3153 3006 3124 6672 3302 3091'),
    'poke': ('物理消耗', '技能 物理 远程 急速', '126697 3158 3004 6694 6676 3814'),
    'ez': ('咒刃消耗', '技能 物理 远程 特效 急速 普攻', '3078 3004 3158 6694 3161 3072'),
    'burst': ('法术爆发', '技能 法强 爆发 急速', '6655 3020 4645 3089 3135 3157'),
    'burn': ('持续灼烧', '技能 法强 灼烧 急速', '2503 3020 6653 3116 3135 3089'),
    'magic': ('法术近战', '技能 法强 生存', '3152 3020 4633 3157 3089 3135'),
    'apattack': ('法强特效', '技能 普攻 法强 攻速 特效', '3115 3006 3124 3089 3135 3157'),
    'tank': ('前排承伤', '坦度 生命 生存 双抗', '3084 3111 3068 2504 6665 3083'),
    'bruiser': ('战士续航', '技能 普攻 物理 生命 续航', '6610 3047 3071 3053 6333 3065'),
    'assassin': ('穿甲爆发', '技能 物理 爆发', '3142 3158 6696 6694 3814 6698'),
    'enchant': ('治疗护盾', '技能 辅助 治疗 护盾 急速', '6617 3158 3504 3107 6616 3222'),
    'guard': ('防护辅助', '技能 辅助 坦度 双抗 生命 护盾', '3190 3111 3109 3050 3075 6665')
}
# DDragon uses 126697 for the ARAM version of Hubris.
GROUPS = {
    'crit': 'Akshan Aphelios Ashe Caitlyn Draven Jhin Jinx Lucian MissFortune Nilah Quinn Samira Senna Sivir Tristana Twitch Xayah Yasuo Yone Yunara Zeri Tryndamere Graves',
    'onhit': 'Belveth Kaisa Kalista Kindred KogMaw MasterYi Varus Vayne',
    'poke': 'Corki Jayce Smolder',
    'ez': 'Ezreal',
    'burst': 'Ahri Anivia Annie Aurora Fiddlesticks Heimerdinger Hwei Karthus Kennen Leblanc Lissandra Lux Mel Neeko Nidalee Orianna Ryze Seraphine Syndra Taliyah TwistedFate Veigar Velkoz Vex Viktor Xerath Ziggs Zilean Zoe',
    'burn': 'AurelionSol Brand Cassiopeia Lillia Malzahar Morgana Rumble Singed Swain Teemo Zyra',
    'magic': 'Akali Diana Ekko Elise Evelynn Fizz Galio Gragas Gwen Kassadin Katarina Mordekaiser Shaco Sylas Vladimir',
    'apattack': 'Azir Kayle',
    'tank': 'Alistar Amumu Chogath DrMundo KSante Malphite Maokai Nautilus Nunu Ornn Rammus Sejuani Shen Sion Skarner TahmKench Udyr Volibear Zac',
    'bruiser': 'Aatrox Ambessa Briar Camille Darius Fiora Garen Gnar Hecarim Illaoi Irelia JarvanIV Jax Kayn Kled LeeSin MonkeyKing Nasus Nocturne Olaf Pantheon Poppy RekSai Renekton Riven Sett Shyvana Trundle Urgot Vi Viego Warwick XinZhao Yorick Zaahen Gangplank',
    'assassin': 'Locke Khazix Naafiri Pyke Qiyana Rengar Talon Zed',
    'enchant': 'Ivern Janna Karma Lulu Milio Nami Renata Sona Soraka Yuumi',
    'guard': 'Bard Blitzcrank Braum Leona Rakan Rell Taric Thresh'
}
# A feature being absent means no bonus. It is not proof the champion cannot trigger it.
FEATURES = {
    '位移': 'Aatrox Ahri Akali Akshan Alistar Ambessa Amumu Aurora Azir Belveth Braum Briar Caitlyn Camille Corki Diana Ekko Elise Ezreal Fiora Fizz Galio Gnar Gragas Graves Gwen Hecarim Irelia JarvanIV Jax Jayce Kaisa Kalista Kassadin Katarina Kayn Khazix Kindred Kled KSante Leblanc LeeSin Leona Lissandra Lucian Malphite Maokai Mel Milio MonkeyKing Naafiri Nidalee Nilah Nocturne Ornn Pantheon Poppy Pyke Qiyana Quinn Rakan RekSai Rell Renekton Rengar Riven Samira Sejuani Shaco Shen Shyvana Sylas TahmKench Talon Tristana Tryndamere Vayne Vi Viego Warwick XinZhao Yasuo Yone Yuumi Zac Zed Zeri Ziggs Zoe',
    '控制': 'Aatrox Ahri Alistar Amumu Anivia Annie Aphelios Ashe AurelionSol Aurora Azir Bard Blitzcrank Brand Braum Briar Caitlyn Camille Cassiopeia Chogath Darius Diana Draven Elise Evelynn Fiddlesticks Fiora Galio Gnar Gragas Hecarim Heimerdinger Hwei Irelia Ivern Janna JarvanIV Jax Jayce Jhin Jinx Karma Kennen Kled KSante Leblanc LeeSin Leona Lissandra Lulu Lux Malphite Maokai Morgana Nami Nautilus Neeko Nocturne Nunu Ornn Pantheon Poppy Pyke Qiyana Quinn Rakan Rammus RekSai Rell Renata Renekton Rengar Riven Ryze Sejuani Senna Seraphine Sett Shaco Shen Singed Sion Skarner Sona Swain Sylas Syndra TahmKench Taliyah Taric Thresh Tristana TwistedFate Udyr Urgot Varus Vayne Veigar Velkoz Vex Vi Viego Viktor Warwick XinZhao Yasuo Yone Zac Ziggs Zilean Zoe Zyra',
    '远程': 'Ashe Ahri Anivia AurelionSol Brand Caitlyn Corki Ezreal Hwei Jayce Jhin Jinx Kaisa Karma KogMaw Lux Mel MissFortune Morgana Nidalee Seraphine Senna Smolder Syndra Varus Velkoz Viktor Xerath Ziggs Zoe Zyra',
    '治疗': 'Alistar Bard Fiora Janna Kayle Milio Nami Nidalee Rakan Senna Seraphine Sona Soraka Taric Yuumi',
    '续航': 'Aatrox Briar Camille Darius DrMundo Fiora Hecarim Illaoi Irelia Kayn Maokai Mordekaiser Nasus Nunu Olaf Renekton Soraka Swain Sylas Trundle Tryndamere Vladimir Volibear Warwick XinZhao Zac',
    '护盾': 'Annie Ivern Janna Karma LeeSin Lulu Lux Milio Morgana Orianna Rakan Renata Senna Seraphine Shen Sona Taric Thresh Yuumi',
    '灼烧': 'Brand Cassiopeia Darius Lillia Malzahar Mordekaiser Morgana Rumble Singed Swain Teemo Twitch Zyra',
    '成长': 'AurelionSol Chogath Kindred Nasus Senna Sion Smolder Swain Thresh Veigar',
    '召唤': 'Annie Elise Heimerdinger Ivern Malzahar Naafiri Shaco Yorick Zyra',
    '旋转': 'Garen Katarina Samira MonkeyKing Tryndamere',
    '大招': 'Amumu Annie Ashe Brand Diana Fiddlesticks Galio Gnar JarvanIV Jhin Jinx Karthus Katarina Kennen Leona Lux Malphite Malzahar MissFortune Neeko Orianna Pantheon Rumble Sejuani Seraphine Sona Swain Sylas Varus Veigar Velkoz MonkeyKing Xerath Ziggs Zilean',
    '特效': 'Akshan Azir Belveth Ezreal Irelia Jax Kaisa Kalista Katarina Kayle KogMaw Lucian MasterYi Shyvana Teemo Trundle Twitch TwistedFate Urgot Varus Vayne Viego Warwick XinZhao',
}
ALIASES = {
    'Ezreal':'ez 小黄毛 探险家','MissFortune':'mf 女枪 好运姐','TwistedFate':'tf 卡牌','MonkeyKing':'猴子 孙悟空','MasterYi':'剑圣 js yi',
    'Vayne':'vn 薇恩','Malphite':'石头人','Lux':'拉克丝 光辉','Jinx':'金克丝 萝莉','Jhin':'烬 戏命师','Ashe':'寒冰 艾希',
    'Brand':'火男','Ziggs':'炸弹人','Blitzcrank':'机器人','Volibear':'狗熊','DrMundo':'蒙多','Nasus':'狗头','Warwick':'狼人',
    'Darius':'诺手','Garen':'盖伦 德玛','Zed':'劫','Yasuo':'亚索','Yone':'永恩','KogMaw':'大嘴','Tristana':'小炮',
    'Caitlyn':'女警','Lucian':'卢锡安 奥巴马','Karthus':'死歌','Veigar':'小法 小法师','Nidalee':'豹女','Zilean':'时光 老头',
    'Leona':'日女','Alistar':'牛头','Nautilus':'泰坦','Chogath':'大虫子','Sona':'琴女','Soraka':'奶妈','Lulu':'璐璐 露露',
    'Renekton':'鳄鱼','Malzahar':'蚂蚱','Leblanc':'妖姬','Rengar':'狮子狗','Khazix':'螳螂','Trundle':'巨魔',
    'Aatrox':'剑魔','Fiora':'剑姬','LeeSin':'盲僧 瞎子','Irelia':'刀妹','Kayn':'凯隐','Katarina':'卡特','Gangplank':'船长','Elise':'蜘蛛',
    'Kaisa':'卡莎','Anivia':'冰鸟','Fiddlesticks':'稻草人','Hecarim':'人马','Orianna':'发条','Amumu':'木木','Shaco':'小丑',
    'Evelynn':'寡妇','Vladimir':'吸血鬼','Zyra':'婕拉','Yuumi':'猫咪','Mordekaiser':'铁男','Udyr':'乌迪尔','Fizz':'小鱼人',
    'Annie':'安妮','Sion':'塞恩 老司机','Lissandra':'冰女','Nami':'娜美','Nocturne':'梦魇','Rumble':'兰博','Viktor':'维克托 三只手',
    'Ivern':'翠神','Nunu':'努努 雪人','Teemo':'提莫 tm','Ryze':'流浪 光头','Kennen':'凯南 电耗子',
    'Twitch':'老鼠','Riven':'锐雯 瑞文','Kassadin':'卡萨丁','Kayle':'天使','Rammus':'龙龟','Talon':'男刀','Graves':'男枪'
}
