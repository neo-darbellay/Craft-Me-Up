@tool
extends EditorScript

const GRASS_SOURCE = "res://sprites/Ground_Grass_Grayscale.png"
const LEAVES_SOURCE = "res://sprites/AboveGround_Leaves_Grayscale.png"
const WATER_SOURCE = "res://sprites/Ground_Water_Grayscale.png"

const GRASS_COLORMAP = "res://sprites/grass.png"
const LEAVES_COLORMAP = "res://sprites/foliage.png"

const OUTPUT_GRASS_PATH = "res://sprites/Ground_%s_Grass.png"
const OUTPUT_LEAVES_PATH = "res://sprites/AboveGround_%s_Leaves.png"
const OUTPUT_WATER_PATH = "res://sprites/Ground_%s_Water.png"

# Température, humidité et couleur de l'eau des biomes
const BIOMES = {
	"Plains": {
		"climate": Vector2(0.8, 0.4),
		"water_color": "#3f76e4",
	},
	"Jungle": {
		"climate": Vector2(0.95, 0.9),
		"water_color": "#3f76e4",
	},
}

func _run() -> void:
	var grass = Image.load_from_file(GRASS_SOURCE)
	var leaves = Image.load_from_file(LEAVES_SOURCE)
	var water = Image.load_from_file(WATER_SOURCE)

	var grass_colormap = Image.load_from_file(GRASS_COLORMAP)
	var leaves_colormap = Image.load_from_file(LEAVES_COLORMAP)

	if grass == null or grass.is_empty():
		push_error("Impossible de charger la texture de l'herbe.")
		return

	if leaves == null or leaves.is_empty():
		push_error("Impossible de charger la texture des feuilles.")
		return

	if water == null or water.is_empty():
		push_error("Impossible de charger la texture de l'eau.")
		return

	if grass_colormap == null or grass_colormap.is_empty():
		push_error("Impossible de charger la colormap de l'herbe.")
		return

	if leaves_colormap == null or leaves_colormap.is_empty():
		push_error("Impossible de charger la colormap des feuilles.")
		return

	grass.convert(Image.FORMAT_RGBA8)
	leaves.convert(Image.FORMAT_RGBA8)
	water.convert(Image.FORMAT_RGBA8)

	grass_colormap.convert(Image.FORMAT_RGBA8)
	leaves_colormap.convert(Image.FORMAT_RGBA8)

	for biome in BIOMES:
		var biome_data: Dictionary = BIOMES[biome]
		var climate: Vector2 = biome_data["climate"]

		var temperature = climate.x
		var downfall = climate.y

		var color_x = clampi(int((1.0 - temperature) * 255.0), 0, 255)
		var color_y = clampi(int((1.0 - temperature * downfall) * 255.0), 0, 255)

		var grass_color = grass_colormap.get_pixel(color_x, color_y)
		var leaves_color = leaves_colormap.get_pixel(color_x, color_y)
		var water_color = Color.from_string(biome_data["water_color"], Color.WHITE)

		print(biome, " grass: #", grass_color.to_html(false))
		print(biome, " leaves: #", leaves_color.to_html(false))
		print(biome, " water: #", water_color.to_html(false))

		var grass_image = _tint_image(grass, grass_color)
		var leaves_image = _tint_image(leaves, leaves_color)
		var water_image = _tint_image(water, water_color)

		var grass_output = OUTPUT_GRASS_PATH % biome
		var leaves_output = OUTPUT_LEAVES_PATH % biome
		var water_output = OUTPUT_WATER_PATH % biome

		_save_image(grass_image, grass_output)
		_save_image(leaves_image, leaves_output)
		_save_image(water_image, water_output)

	EditorInterface.get_resource_filesystem().scan()
	print("Toutes les textures ont été générées.")

func _tint_image(source: Image, tint: Color) -> Image:
	var result = source.duplicate()

	for x in range(result.get_width()):
		for y in range(result.get_height()):
			var pixel = result.get_pixel(x, y)

			if pixel.a == 0.0:
				continue

			var brightness = pixel.r

			result.set_pixel(x, y, Color(
				tint.r * brightness,
				tint.g * brightness,
				tint.b * brightness,
				pixel.a
			))

	return result

func _save_image(image: Image, path: String) -> void:
	var error = image.save_png(path)

	if error != OK:
		push_error("Impossible d'enregistrer : " + path)
	else:
		print("Generated: ", path)
