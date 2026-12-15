#!/usr/bin/env python3
"""Generates a small, fully fictional Jellyfin library used by the render tests.

Movies and series come with NFO metadata (genres, actors, directors, studios,
tags, ratings) and artwork (poster, fanart, logo) so that every suggestion
mode of the plugin can be exercised without any internet metadata provider.

Usage: generate_media.py <output dir> <sample video file>
"""
import os
import shutil
import sys
from xml.sax.saxutils import escape

from PIL import Image, ImageDraw, ImageFont

MOVIES = [
    ("Les Étoiles Lointaines", 2019, ["Science-Fiction", "Aventure"], ["Léa Martin", "Hugo Bernard"], "Claire Dubois", "Nébula Films", ["espace", "exploration"], 7.8),
    ("Orbite Silencieuse", 2021, ["Science-Fiction", "Thriller"], ["Léa Martin", "Paul Garnier"], "Claire Dubois", "Nébula Films", ["espace", "survie"], 7.1),
    ("Le Dernier Rivage", 2015, ["Drame", "Romance"], ["Sophie Laurent", "Marc Petit"], "Antoine Leroy", "Studio Azur", ["mer", "amour"], 6.9),
    ("Rires en Cascade", 2018, ["Comédie"], ["Julien Moreau", "Sophie Laurent"], "Nina Faure", "Studio Azur", ["famille", "vacances"], 6.2),
    ("Poursuite Nocturne", 2020, ["Action", "Thriller"], ["Hugo Bernard", "Karim Haddad"], "Thomas Roux", "Fer Rouge Productions", ["vengeance", "ville"], 7.0),
    ("Code Écarlate", 2022, ["Action"], ["Karim Haddad", "Emma Girard"], "Thomas Roux", "Fer Rouge Productions", ["espionnage"], 6.5),
    ("La Forêt des Murmures", 2017, ["Horreur", "Thriller"], ["Emma Girard", "Lucas Fontaine"], "Inès Mercier", "Ombre Studio", ["forêt", "surnaturel"], 6.4),
    ("Petits Pas", 2016, ["Animation", "Familial"], ["Chloé Blanc"], "Nina Faure", "Pixel Lune", ["amitié", "animaux"], 7.4),
    ("Le Gardien du Temps", 2023, ["Science-Fiction", "Aventure"], ["Hugo Bernard", "Chloé Blanc"], "Claire Dubois", "Nébula Films", ["voyage dans le temps"], 8.1),
    ("Mémoires d'Hiver", 2014, ["Drame"], ["Marc Petit"], "Antoine Leroy", "Studio Azur", ["famille", "deuil"], 7.3),
    ("Les Racines du Ciel Bleu", 2012, ["Documentaire"], [], "Inès Mercier", "Terre Vive", ["nature", "écologie"], 7.9),
    ("Duel au Sommet", 2019, ["Action", "Aventure"], ["Karim Haddad", "Léa Martin"], "Thomas Roux", "Fer Rouge Productions", ["montagne"], 6.8),
    ("Un Été à Lisbonne", 2021, ["Romance", "Comédie"], ["Sophie Laurent", "Julien Moreau"], "Nina Faure", "Studio Azur", ["voyage", "amour"], 6.6),
    ("Le Signal", 2018, ["Science-Fiction", "Horreur"], ["Lucas Fontaine", "Emma Girard"], "Inès Mercier", "Ombre Studio", ["espace", "surnaturel"], 6.7),
    ("Brigade Fantôme", 2024, ["Action", "Comédie"], ["Julien Moreau", "Karim Haddad"], "Thomas Roux", "Fer Rouge Productions", ["police"], 6.1),
    ("Lumière d'Ailleurs", 2022, ["Animation", "Science-Fiction"], ["Chloé Blanc"], "Claire Dubois", "Pixel Lune", ["espace", "amitié"], 7.6),
]

SERIES = [
    ("Station Andromède", 2020, ["Science-Fiction", "Drame"], ["Léa Martin", "Paul Garnier"], "Nébula TV", ["espace"], 8.0),
    ("Les Enquêtes de Margaux", 2018, ["Crime", "Drame"], ["Sophie Laurent"], "Canal Azur", ["enquête"], 7.2),
    ("Colocs", 2019, ["Comédie"], ["Julien Moreau"], "Canal Azur", ["amitié"], 6.9),
    ("Terres Sauvages", 2021, ["Documentaire"], [], "Terre Vive", ["nature"], 8.3),
    ("Ombres", 2022, ["Horreur", "Thriller"], ["Emma Girard", "Lucas Fontaine"], "Ombre Studio", ["surnaturel"], 7.0),
    ("Héros de Poche", 2017, ["Animation", "Aventure"], ["Chloé Blanc"], "Pixel Lune", ["amitié"], 7.5),
]

PALETTE = [
    ((22, 40, 90), (120, 30, 110)), ((10, 80, 70), (200, 160, 40)), ((90, 20, 20), (230, 120, 40)),
    ((30, 30, 30), (90, 140, 200)), ((60, 10, 80), (20, 160, 200)), ((15, 70, 30), (180, 210, 90)),
]


def font(size):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
                 "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def gradient(size, colors):
    width, height = size
    top, bottom = colors
    image = Image.new("RGB", size)
    draw = ImageDraw.Draw(image)
    for y in range(height):
        ratio = y / max(1, height - 1)
        color = tuple(int(top[i] + (bottom[i] - top[i]) * ratio) for i in range(3))
        draw.line([(0, y), (width, y)], fill=color)
    # A few decorative circles so that images are not flat.
    for i in range(6):
        r = int(min(size) * (0.08 + 0.04 * i))
        cx = int(width * (0.15 + 0.14 * i))
        cy = int(height * (0.3 + 0.08 * (i % 3)))
        draw.ellipse([cx - r, cy - r, cx + r, cy + r], outline=(255, 255, 255), width=2)
    return image


def centered_text(draw, size, text, fnt, fill):
    box = draw.textbbox((0, 0), text, font=fnt)
    w, h = box[2] - box[0], box[3] - box[1]
    draw.text(((size[0] - w) / 2, (size[1] - h) / 2), text, font=fnt, fill=fill)


def artwork(folder, title, index, with_logo):
    colors = PALETTE[index % len(PALETTE)]
    fanart = gradient((1280, 720), colors)
    ImageDraw.Draw(fanart).text((40, 640), title, font=font(42), fill=(255, 255, 255))
    fanart.save(os.path.join(folder, "fanart.jpg"), quality=85)

    poster = gradient((600, 900), (colors[1], colors[0]))
    centered_text(ImageDraw.Draw(poster), poster.size, title[:18], font(40), (255, 255, 255))
    poster.save(os.path.join(folder, "poster.jpg"), quality=85)

    if with_logo:
        logo = Image.new("RGBA", (800, 310), (0, 0, 0, 0))
        centered_text(ImageDraw.Draw(logo), logo.size, title.upper()[:20], font(64), (255, 255, 255, 255))
        logo.save(os.path.join(folder, "logo.png"))


def people_xml(actors, director):
    xml = ""
    for order, actor in enumerate(actors):
        xml += f"  <actor><name>{escape(actor)}</name><role>Rôle {order + 1}</role><type>Actor</type><order>{order}</order></actor>\n"
    if director:
        xml += f"  <director>{escape(director)}</director>\n"
    return xml


def common_xml(title, year, genres, studio, tags, rating):
    xml = f"  <title>{escape(title)}</title>\n  <year>{year}</year>\n  <premiered>{year}-06-01</premiered>\n"
    xml += f"  <plot>{escape(title)} est un titre fictif généré pour les tests de rendu de Random Card.</plot>\n"
    xml += f"  <rating>{rating}</rating>\n"
    xml += "".join(f"  <genre>{escape(g)}</genre>\n" for g in genres)
    xml += f"  <studio>{escape(studio)}</studio>\n"
    xml += "".join(f"  <tag>{escape(t)}</tag>\n" for t in tags)
    return xml


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        sys.exit(1)
    root, sample = sys.argv[1], sys.argv[2]
    movies_dir = os.path.join(root, "movies")
    shows_dir = os.path.join(root, "shows")
    os.makedirs(movies_dir, exist_ok=True)
    os.makedirs(shows_dir, exist_ok=True)

    for index, (title, year, genres, actors, director, studio, tags, rating) in enumerate(MOVIES):
        name = f"{title} ({year})"
        folder = os.path.join(movies_dir, name)
        os.makedirs(folder, exist_ok=True)
        shutil.copyfile(sample, os.path.join(folder, name + ".mkv"))
        with open(os.path.join(folder, "movie.nfo"), "w", encoding="utf-8") as nfo:
            nfo.write('<?xml version="1.0" encoding="utf-8" standalone="yes"?>\n<movie>\n')
            nfo.write(common_xml(title, year, genres, studio, tags, rating))
            nfo.write(people_xml(actors, director))
            nfo.write("</movie>\n")
        artwork(folder, title, index, with_logo=index % 3 != 2)

    for index, (title, year, genres, actors, studio, tags, rating) in enumerate(SERIES):
        folder = os.path.join(shows_dir, title)
        season = os.path.join(folder, "Season 01")
        os.makedirs(season, exist_ok=True)
        with open(os.path.join(folder, "tvshow.nfo"), "w", encoding="utf-8") as nfo:
            nfo.write('<?xml version="1.0" encoding="utf-8" standalone="yes"?>\n<tvshow>\n')
            nfo.write(common_xml(title, year, genres, studio, tags, rating))
            nfo.write(people_xml(actors, None))
            nfo.write("</tvshow>\n")
        for episode in (1, 2):
            shutil.copyfile(sample, os.path.join(season, f"{title} - S01E0{episode}.mkv"))
        artwork(folder, title, index + 3, with_logo=index % 2 == 0)

    print(f"Generated {len(MOVIES)} movies and {len(SERIES)} series in {root}")


if __name__ == "__main__":
    main()
