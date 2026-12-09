// Daily forecast periods and measurements; merge into each language's existing strings.
function pbForecastMerge(prev, extra) {
  const next = { ...prev };
  for (const [lang, pack] of Object.entries(extra)) {
    const old = next[lang] || {};
    next[lang] = { ...old, strings: { ...old.strings, ...pack.strings } };
  }
  return next;
}
window.PhoneBoxLocaleData = Object.assign(pbForecastMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "fc.rainChance": "Rain chance",
      "fc.humidity": "All-day humidity",
      "s.updates.repo": "Update repository"
    }
  },
  "zh": {
    "strings": {
      "fc.rainChance": "降水概率",
      "fc.humidity": "全天平均湿度",
      "s.updates.repo": "更新仓库"
    }
  },
  "zh-Hant": {
    "strings": {
      "fc.rainChance": "降水機率",
      "fc.humidity": "全天平均濕度",
      "s.updates.repo": "更新儲存庫"
    }
  },
  "tr": {
    "strings": {
      "fc.rainChance": "Yağış olasılığı",
      "fc.humidity": "Günlük nem",
      "s.updates.repo": "Güncelleme deposu"
    }
  },
  "de": {
    "strings": {
      "fc.rainChance": "Regenwahrscheinlichkeit",
      "fc.humidity": "Tagesfeuchtigkeit",
      "s.updates.repo": "Update-Repository"
    }
  },
  "fr": {
    "strings": {
      "fc.rainChance": "Risque de pluie",
      "fc.humidity": "Humidité journalière",
      "s.updates.repo": "Dépôt des mises à jour"
    }
  },
  "es": {
    "strings": {
      "fc.rainChance": "Probabilidad de lluvia",
      "fc.humidity": "Humedad diaria",
      "s.updates.repo": "Repositorio de actualizaciones"
    }
  },
  "it": {
    "strings": {
      "fc.rainChance": "Probabilità di pioggia",
      "fc.humidity": "Umidità giornaliera",
      "s.updates.repo": "Repository degli aggiornamenti"
    }
  },
  "pt": {
    "strings": {
      "fc.rainChance": "Probabilidade de chuva",
      "fc.humidity": "Humidade diária",
      "s.updates.repo": "Repositório de atualizações"
    }
  },
  "pt-BR": {
    "strings": {
      "fc.rainChance": "Probabilidade de chuva",
      "fc.humidity": "Umidade diária",
      "s.updates.repo": "Repositório de atualizações"
    }
  },
  "ro": {
    "strings": {
      "fc.rainChance": "Probabilitate de ploaie",
      "fc.humidity": "Umiditate zilnică",
      "s.updates.repo": "Depozit de actualizări"
    }
  },
  "nl": {
    "strings": {
      "fc.rainChance": "Regenkans",
      "fc.humidity": "Dagvochtigheid",
      "s.updates.repo": "Updaterepository"
    }
  },
  "pl": {
    "strings": {
      "fc.rainChance": "Szansa opadów",
      "fc.humidity": "Wilgotność dobowa",
      "s.updates.repo": "Repozytorium aktualizacji"
    }
  },
  "ru": {
    "strings": {
      "fc.rainChance": "Вероятность осадков",
      "fc.humidity": "Влажность за сутки",
      "s.updates.repo": "Репозиторий обновлений"
    }
  },
  "el": {
    "strings": {
      "fc.rainChance": "Πιθανότητα βροχής",
      "fc.humidity": "Ημερήσια υγρασία",
      "s.updates.repo": "Αποθετήριο ενημερώσεων"
    }
  },
  "vi": {
    "strings": {
      "fc.rainChance": "Khả năng mưa",
      "fc.humidity": "Độ ẩm cả ngày",
      "s.updates.repo": "Kho cập nhật"
    }
  },
  "ja": {
    "strings": {
      "fc.rainChance": "降水確率",
      "fc.humidity": "終日の平均湿度",
      "s.updates.repo": "更新リポジトリ"
    }
  },
  "ko": {
    "strings": {
      "fc.rainChance": "강수 확률",
      "fc.humidity": "종일 평균 습도",
      "s.updates.repo": "업데이트 저장소"
    }
  },
  "id": {
    "strings": {
      "fc.rainChance": "Peluang hujan",
      "fc.humidity": "Kelembapan harian",
      "s.updates.repo": "Repositori pembaruan"
    }
  },
  "th": {
    "strings": {
      "fc.rainChance": "โอกาสฝนตก",
      "fc.humidity": "ความชื้นเฉลี่ยทั้งวัน",
      "s.updates.repo": "คลังอัปเดต"
    }
  },
  "uk": {
    "strings": {
      "fc.rainChance": "Імовірність опадів",
      "fc.humidity": "Вологість за добу",
      "s.updates.repo": "Репозиторій оновлень"
    }
  },
  "hi": {
    "strings": {
      "fc.rainChance": "बारिश की संभावना",
      "fc.humidity": "पूरे दिन की आर्द्रता",
      "s.updates.repo": "अपडेट रिपॉज़िटरी"
    }
  },
  "cs": {
    "strings": {
      "fc.rainChance": "Pravděpodobnost deště",
      "fc.humidity": "Celodenní vlhkost",
      "s.updates.repo": "Repozitář aktualizací"
    }
  },
  "ar": {
    "strings": {
      "fc.rainChance": "احتمال المطر",
      "fc.humidity": "رطوبة اليوم",
      "s.updates.repo": "مستودع التحديثات"
    }
  }
}));
